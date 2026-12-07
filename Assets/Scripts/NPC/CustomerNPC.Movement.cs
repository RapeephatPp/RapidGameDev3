using System.Collections;
using UnityEngine;

public partial class CustomerNPC
{
    protected void IgnorePhysicalCollisions()
    {
        Collider2D myCol = GetComponent<Collider2D>();
        if (myCol == null) return;

        // Ignore collisions with player
        GameObject player = GetPlayer();
        if (player != null)
        {
            Collider2D[] pCols = player.GetComponentsInChildren<Collider2D>();
            foreach (var pCol in pCols)
            {
                if (pCol != null) Physics2D.IgnoreCollision(myCol, pCol, true);
            }
        }

        // Ignore collisions with other active customers
        for (int i = 0; i < ActiveNPCs.Count; i++)
        {
            var other = ActiveNPCs[i];
            if (other != this && other != null)
            {
                Collider2D otherCol = other.GetComponent<Collider2D>();
                if (otherCol != null)
                {
                    Physics2D.IgnoreCollision(myCol, otherCol, true);
                }
            }
        }
    }

    /// <summary>
    /// Snaps and locks NPC feet to the solid ground collider directly underneath target position.
    /// Incorporates feetGroundOffset to counteract sprite pivot offset and ensure feet touch the floor planks.
    /// </summary>
    protected float GetGroundedY(float targetX, float currentY)
    {
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;

        Vector2 rayOrigin = new Vector2(targetX, currentY + 1.2f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, 4.5f, groundMask);

        foreach (var hit in hits)
        {
            if (hit.collider != null && !hit.collider.isTrigger && hit.collider.gameObject != gameObject)
            {
                return hit.point.y + feetGroundOffset;
            }
        }

        return currentY;
    }

    protected bool IsStandingPatron()
    {
        return personality == CustomerPersonality.CounterCowboy ||
               (assignedTable != null && assignedTable.IsStandingSpot) ||
               (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing);
    }

    protected void ReleaseAssignedSeat()
    {
        if (assignedTable != null)
        {
            assignedTable.VacateSeat(this);
            assignedTable = null;
        }
        assignedSeatSlot = null;
    }

    protected virtual CustomerVisualState GetWalkVisualState(int dir) =>
        dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft;

    protected void WalkTowardsX(float targetX, float speed)
    {
        float diffX = targetX - transform.position.x;
        int dir = (diffX > 0f) ? 1 : -1;
        if (visuals != null)
        {
            visuals.SetFacing(dir);
            visuals.SetState(GetWalkVisualState(dir));
        }

        float nextX = Mathf.MoveTowards(transform.position.x, targetX, speed * Time.deltaTime);
        float nextY = GetGroundedY(nextX, transform.position.y);
        transform.position = new Vector3(nextX, nextY, transform.position.z);
    }

    protected bool TryNavigateStairs(Vector3 targetPos, float speed, float floorThreshold = 2.5f)
    {
        if (Mathf.Abs(transform.position.y - targetPos.y) <= floorThreshold) return false;

        if (currentStairTarget == null || Mathf.Abs(currentStairTarget.transform.position.y - transform.position.y) > floorThreshold)
        {
            currentStairTarget = StairTeleportZone.FindBestStair(transform.position, targetPos);
        }

        if (currentStairTarget == null) return false;

        float stairX = currentStairTarget.transform.position.x;
        if (Mathf.Abs(stairX - transform.position.x) <= 0.25f)
        {
            if (takeStairsRoutine != null) StopCoroutine(takeStairsRoutine);
            takeStairsRoutine = StartCoroutine(TakeStairsRoutine(currentStairTarget));
        }
        else
        {
            WalkTowardsX(stairX, speed);
        }
        return true;
    }

    private void UpdateWalkingToTable()
    {
        if (isTransitioningStairs) return;

        if (isCardTableGambler && (assignedTable == null || !assignedTable.IsCardTableToday || assignedTable.IsTableStolen))
        {
            ReleaseAssignedSeat();
            state = CustomerState.WalkingToExit;
            return;
        }

        walkingToTableTimer += Time.deltaTime;

        // Verify assigned table is still valid
        if (assignedTable != null && assignedTable.GetSlotForCustomer(this) == null && assignedTable.Customer != this && assignedTable.SeatState != TableSeatState.Vacant && assignedTable.SeatState != TableSeatState.Reserved)
        {
            assignedTable = null;
            assignedSeatSlot = null;
        }

        // Anti-stuck watchdog: If walking to table takes more than 10s, re-evaluate closest vacant table (only for solo customers)
        if (!isPartOfGroup && !isCardTableGambler && walkingToTableTimer > 10.0f)
        {
            walkingToTableTimer = 0f;
            bool? wantStanding = (personality == CustomerPersonality.CounterCowboy) ? true : (bool?)false;
            CustomerTable closerTable = CustomerTable.FindAvailableTable(transform.position, 2.2f, wantStanding);
            if (closerTable != null && closerTable != assignedTable)
            {
                if (assignedTable != null) assignedTable.VacateSeat(this);
                assignedTable = closerTable;
                assignedSeatSlot = assignedTable.ReserveSeat(this);
                currentStairTarget = null;
                Debug.Log($"[CustomerNPC] {name} anti-stuck re-route to closer table {closerTable.name}!");
            }
        }

        if (assignedTable == null)
        {
            if (isPartOfGroup && groupMembers != null)
            {
                for (int i = 0; i < groupMembers.Count; i++)
                {
                    var m = groupMembers[i];
                    if (m != null && m != this && m.assignedTable != null)
                    {
                        assignedTable = m.assignedTable;
                        assignedSeatSlot = assignedTable.ReserveSeat(this);
                        walkingToTableTimer = 0f;
                        break;
                    }
                }
            }

            if (assignedTable == null)
            {
                bool? wantStanding = (personality == CustomerPersonality.CounterCowboy) ? true : (bool?)false;
                assignedTable = CustomerTable.FindAvailableTable(transform.position, 12f, wantStanding) ??
                                CustomerTable.FindAvailableTable(transform.position, 12f);
                if (assignedTable != null)
                {
                    assignedSeatSlot = assignedTable.ReserveSeat(this);
                    walkingToTableTimer = 0f;
                }
                else
                {
                    state = CustomerState.WalkingToExit;
                    return;
                }
            }
        }

        Vector3 targetPos = assignedTable != null ? assignedTable.GetSeatPositionForCustomer(this) : transform.position;
        if (TryNavigateStairs(targetPos, walkSpeed, 2.5f))
        {
            return;
        }

        // On the same floor as table
        float diffX = targetPos.x - transform.position.x;
        float dist = Mathf.Abs(diffX);
        bool isStandingSpot = assignedTable != null && (assignedTable.IsStandingSpot || (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing));

        if (dist <= 0.08f)
        {
            float finalY = isStandingSpot
                ? GetGroundedY(targetPos.x, targetPos.y)
                : targetPos.y + feetGroundOffset;
            transform.position = new Vector3(targetPos.x, finalY, transform.position.z);
            StartCoroutine(SitDownRoutine());
        }
        else
        {
            WalkTowardsX(targetPos.x, walkSpeed);
        }
    }

    private IEnumerator SitDownRoutine()
    {
        state = CustomerState.SittingDown;

        bool isStanding = assignedTable != null && (assignedTable.IsStandingSpot || (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing));

        if (assignedTable != null)
        {
            Vector3 targetPos = assignedTable.GetSeatPositionForCustomer(this);
            float seatY = isStanding
                ? GetGroundedY(targetPos.x, targetPos.y)
                : targetPos.y + feetGroundOffset;
            transform.position = new Vector3(targetPos.x, seatY, transform.position.z);
        }

        if (isStanding)
        {
            SetSortingOrder(assignedTable != null ? assignedTable.StandingCustomerSortingOrder : 4);
            if (visuals != null)
            {
                int faceDir = (assignedTable != null && transform.position.x < assignedTable.transform.position.x) ? 1 : -1;
                visuals.SetFacing(faceDir);
                visuals.SetState(CustomerVisualState.Idle);
            }
            if (assignedTable != null)
            {
                assignedTable.OccupySeat(this, assignedSeatSlot);
            }
            StartCoroutine(DecideNextOrderRoutine(UnityEngine.Random.Range(0.4f, 0.8f)));
            yield break;
        }

        // Seated on FrontFacing chair
        SetSortingOrder(assignedTable != null ? assignedTable.SeatedCustomerSortingOrder : -6);
        if (visuals != null)
        {
            visuals.SetFacing(0); // Front facing when sitting
            visuals.SetState(CustomerVisualState.Sit);
        }

        yield return new WaitForSeconds(sitDuration);

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.IdleSit);
        }

        if (assignedTable != null)
        {
            assignedTable.OccupySeat(this, assignedSeatSlot);
        }

        StartCoroutine(DecideNextOrderRoutine(UnityEngine.Random.Range(0.6f, 1.2f)));
    }

    protected IEnumerator StandUpAndExitRoutine()
    {
        state = CustomerState.StandingUp;

        bool wasStanding = (assignedTable != null && assignedTable.IsStandingSpot) ||
                           (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing);

        ReleaseAssignedSeat();
        SetSortingOrder(4);

        if (!wasStanding)
        {
            if (visuals != null)
            {
                visuals.SetState(CustomerVisualState.Sit);
            }

            yield return new WaitForSeconds(standUpDuration);
        }

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.Idle);
        }

        // Ground feet when standing up
        float groundedY = GetGroundedY(transform.position.x, transform.position.y);
        transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

        yield return new WaitForSeconds(0.1f);

        state = CustomerState.WalkingToExit;
    }

    private IEnumerator TakeStairsRoutine(StairTeleportZone stair)
    {
        isTransitioningStairs = true;

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.Idle);
        }

        if (stair != null && stair.StairsSfx != null)
        {
            PlaySound(stair.StairsSfx);
        }

        yield return new WaitForSeconds(0.2f);

        if (stair != null && stair.DestinationPoint != null)
        {
            float destX = stair.DestinationPoint.position.x;
            float destY = GetGroundedY(destX, stair.DestinationPoint.position.y);
            transform.position = new Vector3(destX, destY, transform.position.z);
        }

        currentStairTarget = null;
        yield return new WaitForSeconds(0.15f);

        isTransitioningStairs = false;
        takeStairsRoutine = null;
    }

    public void CancelStairsTransition()
    {
        if (takeStairsRoutine != null)
        {
            StopCoroutine(takeStairsRoutine);
            takeStairsRoutine = null;
        }
        isTransitioningStairs = false;
        currentStairTarget = null;
    }

    /// <summary>
    /// Evicts a seated/waiting patron when a Dine & Dash thief steals their table underneath them.
    /// </summary>
    public void OnTableStolenUnderneath()
    {
        if (IsLeaving) return;

        CancelStairsTransition();
        StopAllCoroutines();
        knockbackCoroutine = null;

        if (orderBubble != null) orderBubble.HideOrder();
        currentOrder = null;
        currentTrayOrder = null;
        assignedTable = null;
        assignedSeatSlot = null;

        state = CustomerState.StandingUp;
        SetSortingOrder(4);
        float groundedY = GetGroundedY(transform.position.x, transform.position.y);
        transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.Idle);
            visuals.PlayHitReaction(Vector2.right * (UnityEngine.Random.value > 0.5f ? 1f : -1f), 0.35f);
        }

        ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.25f, "HEY! MY TABLE?!", new Color(1f, 0.72f, 0.25f), 1.0f);
        ServeJuiceManager.Instance?.SpawnSweatDrop(transform.position + Vector3.up * 1.35f, UnityEngine.Random.value > 0.5f ? 1 : -1);

        StartCoroutine(ShockedTableStolenExitRoutine());
    }

    private IEnumerator ShockedTableStolenExitRoutine()
    {
        yield return new WaitForSeconds(0.35f);
        state = CustomerState.WalkingToExit;
    }

    private void UpdateWalkingToExit(float customSpeed = -1f)
    {
        if (isTransitioningStairs) return;

        float actualSpeed = (customSpeed > 0f) ? customSpeed : walkSpeed;
        if (TryNavigateStairs(exitPosition, actualSpeed, 2.5f))
        {
            return;
        }

        // On the same floor as exit door
        float diffX = exitPosition.x - transform.position.x;
        float dist = Mathf.Abs(diffX);

        if (dist <= 0.08f)
        {
            if (state == CustomerState.DashingToExit)
            {
                OnReachedExitWhileDashing();
            }
            OnCleanupBeforeDestroy();
            state = CustomerState.Despawned;
            Destroy(gameObject);
        }
        else
        {
            WalkTowardsX(exitPosition.x, actualSpeed);
        }
    }
}
