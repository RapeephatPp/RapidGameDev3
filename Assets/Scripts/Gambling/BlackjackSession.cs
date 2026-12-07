using System;
using System.Collections.Generic;
using UnityEngine;

public enum BlackjackPhase
{
    IdleBetting,
    PlayerTurn,
    DealerTurn,
    RoundResolved
}

public enum BlackjackOutcome
{
    None,
    PlayerBlackjack,
    PlayerWin,
    DealerWin,
    PlayerBust,
    DealerBust,
    Push
}

/// <summary>
/// Pure C# Saloon Blackjack 21 state machine:
/// 52-card shoe, Ace 11->1 evaluation, Hit/Stand/Double, 1/day Peek, and 3 hands/day cap.
/// </summary>
public class BlackjackSession
{
    private readonly List<PlayingCard> shoe = new List<PlayingCard>(52);
    private readonly List<PlayingCard> dealerHand = new List<PlayingCard>(6);
    private readonly List<PlayingCard> playerHand = new List<PlayingCard>(6);
    private readonly int reshuffleThreshold;

    public int MaxHandsPerDay { get; }
    public bool IsPracticeMode { get; }
    public int HandsPlayedToday { get; private set; }
    public int HandsRemainingToday => Mathf.Max(0, MaxHandsPerDay - HandsPlayedToday);
    public int ShoeRemainingCount => shoe.Count;
    public int ReshuffleThreshold => reshuffleThreshold;
    public bool NeedsReshuffleBeforeDeal => shoe.Count < reshuffleThreshold;
    public bool PeekUsedToday { get; private set; }
    public bool DealerHoleRevealed { get; private set; }
    public bool DealerHolePeeked { get; private set; }
    public int CurrentBet { get; private set; }
    public BlackjackPhase Phase { get; private set; } = BlackjackPhase.IdleBetting;
    public BlackjackOutcome Outcome { get; private set; } = BlackjackOutcome.None;

    public IReadOnlyList<PlayingCard> DealerHand => dealerHand;
    public IReadOnlyList<PlayingCard> PlayerHand => playerHand;

    public bool CanUsePeek =>
        Phase == BlackjackPhase.PlayerTurn &&
        !PeekUsedToday &&
        !DealerHoleRevealed &&
        !DealerHolePeeked &&
        dealerHand.Count >= 2;

    public bool CanDoubleDown =>
        Phase == BlackjackPhase.PlayerTurn &&
        playerHand.Count == 2;

    public BlackjackSession(int maxHandsPerDay = 3, int reshuffleThreshold = 15, bool isPracticeMode = false)
    {
        MaxHandsPerDay = Mathf.Max(1, maxHandsPerDay);
        this.reshuffleThreshold = Mathf.Clamp(reshuffleThreshold, 8, 40);
        IsPracticeMode = isPracticeMode;
        ShuffleShoe();
    }

    public void ResetForNewDay()
    {
        HandsPlayedToday = 0;
        PeekUsedToday = false;
        DealerHoleRevealed = false;
        DealerHolePeeked = false;
        CurrentBet = 0;
        dealerHand.Clear();
        playerHand.Clear();
        Phase = BlackjackPhase.IdleBetting;
        Outcome = BlackjackOutcome.None;
        ShuffleShoe();
    }

    public void ShuffleShoe(System.Random rng = null)
    {
        shoe.Clear();
        for (int s = 0; s < 4; s++)
        {
            for (int r = 0; r < 13; r++)
            {
                shoe.Add(new PlayingCard((CardSuit)s, (CardRank)r));
            }
        }

        for (int i = shoe.Count - 1; i > 0; i--)
        {
            int swapIndex = rng != null ? rng.Next(0, i + 1) : UnityEngine.Random.Range(0, i + 1);
            PlayingCard tmp = shoe[i];
            shoe[i] = shoe[swapIndex];
            shoe[swapIndex] = tmp;
        }
    }

    public static int EvaluateHand(IReadOnlyList<PlayingCard> hand, out bool isSoft, out bool isNaturalBlackjack)
    {
        return EvaluateHand(hand, hand != null ? hand.Count : 0, out isSoft, out isNaturalBlackjack);
    }

    public static int EvaluateHand(IReadOnlyList<PlayingCard> hand, int count, out bool isSoft, out bool isNaturalBlackjack)
    {
        isSoft = false;
        isNaturalBlackjack = false;
        if (hand == null || hand.Count == 0 || count <= 0) return 0;

        int limit = Mathf.Min(count, hand.Count);
        int total = 0;
        int aceCount = 0;
        for (int i = 0; i < limit; i++)
        {
            total += hand[i].BaseBlackjackValue;
            if (hand[i].Rank == CardRank.Ace) aceCount++;
        }

        while (total > 21 && aceCount > 0)
        {
            total -= 10;
            aceCount--;
        }

        isSoft = aceCount > 0;
        isNaturalBlackjack = limit == 2 && total == 21;
        return total;
    }

    public static readonly int[] ChipDenominations = { 100, 50, 10, 5, 1 };

    public static void DecomposeAmountToChipIndices(int amount, List<int> outDenomIndices, int maxChips = 80)
    {
        if (outDenomIndices == null) return;
        outDenomIndices.Clear();
        if (amount <= 0 || maxChips <= 0) return;

        int remaining = amount;
        for (int d = 0; d < ChipDenominations.Length && remaining > 0 && outDenomIndices.Count < maxChips; d++)
        {
            int value = ChipDenominations[d];
            while (remaining >= value && outDenomIndices.Count < maxChips)
            {
                outDenomIndices.Add(d);
                remaining -= value;
            }
        }
    }

    public static void AddAmountToChipCountsWithCarry(int addedAmount, int[] denomCounts, int maxTotalChips = 80, int carryThreshold = 10)
    {
        if (denomCounts == null || denomCounts.Length < ChipDenominations.Length || addedAmount <= 0 || maxTotalChips <= 0) return;

        int remaining = addedAmount;
        for (int d = 0; d < ChipDenominations.Length && remaining > 0; d++)
        {
            int value = ChipDenominations[d];
            int count = remaining / value;
            if (count > 0)
            {
                denomCounts[d] += count;
                remaining -= count * value;
            }
        }

        int threshold = Mathf.Max(2, carryThreshold);
        for (int d = ChipDenominations.Length - 1; d >= 1; d--)
        {
            int ratio = ChipDenominations[d - 1] / ChipDenominations[d];
            int carryBatch = ((threshold + ratio - 1) / ratio) * ratio;
            int gainedHigher = carryBatch / ratio;
            while (denomCounts[d] >= carryBatch)
            {
                denomCounts[d] -= carryBatch;
                denomCounts[d - 1] += gainedHigher;
            }
        }

        int totalChips = 0;
        int totalValue = 0;
        for (int d = 0; d < ChipDenominations.Length; d++)
        {
            totalChips += denomCounts[d];
            totalValue += denomCounts[d] * ChipDenominations[d];
        }

        if (totalChips > maxTotalChips)
        {
            int rem = totalValue;
            int used = 0;
            for (int d = 0; d < ChipDenominations.Length; d++)
            {
                int v = ChipDenominations[d];
                int take = (rem > 0 && used < maxTotalChips) ? Mathf.Min(rem / v, maxTotalChips - used) : 0;
                denomCounts[d] = take;
                used += take;
                rem -= take * v;
            }
        }
    }

    public int GetPlayerScore(out bool isSoft) => EvaluateHand(playerHand, out isSoft, out _);

    public int GetDealerVisibleScore(out bool isSoft)
    {
        if (dealerHand.Count == 0)
        {
            isSoft = false;
            return 0;
        }

        if (DealerHoleRevealed)
        {
            return EvaluateHand(dealerHand, out isSoft, out _);
        }

        PlayingCard upCard = dealerHand[0];
        isSoft = upCard.Rank == CardRank.Ace;
        return upCard.BaseBlackjackValue;
    }

    public bool CanStartHand(int betAmount)
    {
        return (Phase == BlackjackPhase.IdleBetting || Phase == BlackjackPhase.RoundResolved)
            && (IsPracticeMode || HandsRemainingToday > 0)
            && betAmount > 0;
    }

    public bool StartHand(int betAmount, System.Random rng = null)
    {
        if (!CanStartHand(betAmount)) return false;

        if (!IsPracticeMode)
        {
            HandsPlayedToday++;
        }
        else
        {
            PeekUsedToday = false;
        }
        CurrentBet = betAmount;
        dealerHand.Clear();
        playerHand.Clear();
        DealerHoleRevealed = false;
        DealerHolePeeked = false;
        Outcome = BlackjackOutcome.None;

        if (shoe.Count < reshuffleThreshold)
        {
            ShuffleShoe(rng);
        }

        playerHand.Add(DrawFromShoe(rng));
        dealerHand.Add(DrawFromShoe(rng));
        playerHand.Add(DrawFromShoe(rng));
        dealerHand.Add(DrawFromShoe(rng));

        EvaluateHand(playerHand, out _, out bool playerBj);
        EvaluateHand(dealerHand, out _, out bool dealerBj);

        if (playerBj || dealerBj)
        {
            DealerHoleRevealed = true;
            Phase = BlackjackPhase.RoundResolved;
            if (playerBj && dealerBj)
            {
                Outcome = BlackjackOutcome.Push;
            }
            else if (playerBj)
            {
                Outcome = BlackjackOutcome.PlayerBlackjack;
            }
            else
            {
                Outcome = BlackjackOutcome.DealerWin;
            }
        }
        else
        {
            Phase = BlackjackPhase.PlayerTurn;
        }

        return true;
    }

    public bool Hit(out PlayingCard drawnCard, System.Random rng = null)
    {
        drawnCard = default;
        if (Phase != BlackjackPhase.PlayerTurn) return false;

        drawnCard = DrawFromShoe(rng);
        playerHand.Add(drawnCard);

        int total = EvaluateHand(playerHand, out _, out _);
        if (total > 21)
        {
            DealerHoleRevealed = true;
            Outcome = BlackjackOutcome.PlayerBust;
            Phase = BlackjackPhase.RoundResolved;
        }
        else if (total == 21)
        {
            Phase = BlackjackPhase.DealerTurn;
        }

        return true;
    }

    public bool Stand()
    {
        if (Phase != BlackjackPhase.PlayerTurn) return false;
        Phase = BlackjackPhase.DealerTurn;
        return true;
    }

    public bool DoubleDown(int extraBet, out PlayingCard drawnCard, System.Random rng = null)
    {
        drawnCard = default;
        if (!CanDoubleDown || extraBet <= 0) return false;

        CurrentBet += extraBet;
        drawnCard = DrawFromShoe(rng);
        playerHand.Add(drawnCard);

        int total = EvaluateHand(playerHand, out _, out _);
        if (total > 21)
        {
            DealerHoleRevealed = true;
            Outcome = BlackjackOutcome.PlayerBust;
            Phase = BlackjackPhase.RoundResolved;
        }
        else
        {
            Phase = BlackjackPhase.DealerTurn;
        }

        return true;
    }

    public bool UsePeek()
    {
        if (!CanUsePeek) return false;
        PeekUsedToday = true;
        DealerHolePeeked = true;
        return true;
    }

    public void RevealDealerHole()
    {
        DealerHoleRevealed = true;
    }

    /// <summary>
    /// Steps the dealer turn: reveals hole card, draws 1 card if dealer score &lt; 17 (returning true),
    /// or resolves the round once dealer score >= 17 (returning false).
    /// </summary>
    public bool StepDealerDraw(out PlayingCard drawnCard, System.Random rng = null)
    {
        drawnCard = default;
        if (Phase != BlackjackPhase.DealerTurn) return false;

        DealerHoleRevealed = true;
        int dealerTotal = EvaluateHand(dealerHand, out _, out _);
        if (dealerTotal < 17)
        {
            drawnCard = DrawFromShoe(rng);
            dealerHand.Add(drawnCard);
            return true;
        }

        ResolveDealerComparison();
        return false;
    }

    public int ComputePayout()
    {
        if (Phase != BlackjackPhase.RoundResolved) return 0;

        switch (Outcome)
        {
            case BlackjackOutcome.PlayerBlackjack:
                return CurrentBet + Mathf.RoundToInt(CurrentBet * 1.5f);
            case BlackjackOutcome.PlayerWin:
            case BlackjackOutcome.DealerBust:
                return CurrentBet * 2;
            case BlackjackOutcome.Push:
                return CurrentBet;
            default:
                return 0;
        }
    }

    private void ResolveDealerComparison()
    {
        int dealerTotal = EvaluateHand(dealerHand, out _, out _);
        int playerTotal = EvaluateHand(playerHand, out _, out _);

        if (dealerTotal > 21)
        {
            Outcome = BlackjackOutcome.DealerBust;
        }
        else if (playerTotal > dealerTotal)
        {
            Outcome = BlackjackOutcome.PlayerWin;
        }
        else if (dealerTotal > playerTotal)
        {
            Outcome = BlackjackOutcome.DealerWin;
        }
        else
        {
            Outcome = BlackjackOutcome.Push;
        }

        Phase = BlackjackPhase.RoundResolved;
    }

    private PlayingCard DrawFromShoe(System.Random rng = null)
    {
        if (shoe.Count == 0)
        {
            ShuffleShoe(rng);
        }

        int last = shoe.Count - 1;
        PlayingCard card = shoe[last];
        shoe.RemoveAt(last);
        return card;
    }

    /// <summary>
    /// Self-check assertions for core Blackjack 21 math and daily constraints.
    /// </summary>
    public static void RunSelfCheck()
    {
        // 1. Ace conversion: A + 9 + 5 => 15 (hard), A + 8 => 19 (soft)
        var softHand = new[] { new PlayingCard(CardSuit.Spades, CardRank.Ace), new PlayingCard(CardSuit.Hearts, CardRank.Eight) };
        int softTotal = EvaluateHand(softHand, out bool isSoft1, out bool isBj1);
        Debug.Assert(softTotal == 19 && isSoft1 && !isBj1, "Soft 19 failed");

        var convertedHand = new[]
        {
            new PlayingCard(CardSuit.Spades, CardRank.Ace),
            new PlayingCard(CardSuit.Clubs, CardRank.Nine),
            new PlayingCard(CardSuit.Diamonds, CardRank.Five)
        };
        int convTotal = EvaluateHand(convertedHand, out bool isSoft2, out _);
        Debug.Assert(convTotal == 15 && !isSoft2, "Ace conversion 11->1 failed");

        var twoAces = new[] { new PlayingCard(CardSuit.Spades, CardRank.Ace), new PlayingCard(CardSuit.Hearts, CardRank.Ace) };
        Debug.Assert(EvaluateHand(twoAces, 1, out bool softOne, out _) == 11 && softOne, "Partial 1-card Ace failed");
        Debug.Assert(EvaluateHand(twoAces, 2, out bool softTwo, out _) == 12 && softTwo, "Partial 2-card Aces failed");
        Debug.Assert(EvaluateHand(convertedHand, 2, out _, out _) == 20, "Partial 2-card slice failed");

        // 2. Natural Blackjack detection + Rank mapping
        var natHand = new[] { new PlayingCard(CardSuit.Spades, CardRank.Ace), new PlayingCard(CardSuit.Spades, CardRank.King) };
        int natTotal = EvaluateHand(natHand, out _, out bool isBj2);
        Debug.Assert(natTotal == 21 && isBj2, "Natural Blackjack detection failed");
        Debug.Assert(new PlayingCard(CardSuit.Spades, CardRank.Jack).DeckIndex == 0, "DeckIndex J spades != 0");
        Debug.Assert(new PlayingCard(CardSuit.Hearts, CardRank.Ten).DeckIndex == 51, "DeckIndex 10 hearts != 51");

        // 3. Daily 3-hand cap & Peek 1/day cap
        var rng = new System.Random(42);
        var session = new BlackjackSession(3);
        int played = 0;
        for (int i = 0; i < 4; i++)
        {
            if (session.StartHand(50, rng))
            {
                played++;
                if (session.Phase == BlackjackPhase.PlayerTurn)
                {
                    if (session.CanUsePeek) session.UsePeek();
                    session.Stand();
                }
                while (session.Phase == BlackjackPhase.DealerTurn)
                {
                    session.StepDealerDraw(out _, rng);
                }
                Debug.Assert(session.Phase == BlackjackPhase.RoundResolved, "Round did not resolve cleanly");
            }
        }
        Debug.Assert(played == 3 && session.HandsRemainingToday == 0, "Daily hand cap failed");
        session.ResetForNewDay();
        Debug.Assert(session.HandsRemainingToday == 3 && !session.PeekUsedToday, "Daily reset failed");

        // 4. Bet chip decomposition math
        var chips = new List<int>(80);
        DecomposeAmountToChipIndices(25, chips);
        Debug.Assert(chips.Count == 3 && chips[0] == 2 && chips[1] == 2 && chips[2] == 3, "Chip $25 decomposition failed");
        DecomposeAmountToChipIndices(187, chips);
        Debug.Assert(chips.Count == 8 && chips[0] == 0 && chips[1] == 1 && chips[2] == 2 && chips[5] == 3 && chips[6] == 4 && chips[7] == 4, "Chip $187 decomposition failed");
        DecomposeAmountToChipIndices(9000, chips, 80);
        Debug.Assert(chips.Count == 80 && chips[79] == 0, "Chip $9000 cap failed");

        int[] stackCounts = new int[ChipDenominations.Length];
        for (int i = 0; i < 4; i++) AddAmountToChipCountsWithCarry(25, stackCounts, 80, 10);
        Debug.Assert(stackCounts[1] == 0 && stackCounts[2] == 8 && stackCounts[3] == 4, "4x+$25 small chip stacking failed");
        AddAmountToChipCountsWithCarry(25, stackCounts, 80, 10);
        Debug.Assert(stackCounts[1] == 2 && stackCounts[2] == 0 && stackCounts[3] == 5, "5x+$25 carry consolidation failed");

        int[] fiftyCounts = new int[ChipDenominations.Length];
        for (int i = 0; i < 10; i++) AddAmountToChipCountsWithCarry(50, fiftyCounts, 80, 10);
        Debug.Assert(fiftyCounts[0] == 5 && fiftyCounts[1] == 0, "10x+$50 carry consolidation failed");

        // 5. Practice mode unlimited hands & per-hand Peek
        var practice = new BlackjackSession(3, 15, isPracticeMode: true);
        for (int i = 0; i < 5; i++)
        {
            Debug.Assert(practice.StartHand(5, rng), "Practice hand failed to start");
            if (practice.Phase == BlackjackPhase.PlayerTurn)
            {
                if (practice.CanUsePeek) Debug.Assert(practice.UsePeek(), "Practice peek failed");
                practice.Stand();
            }
            while (practice.Phase == BlackjackPhase.DealerTurn)
            {
                practice.StepDealerDraw(out _, rng);
            }
            Debug.Assert(practice.Phase == BlackjackPhase.RoundResolved, "Practice round did not resolve");
        }
        Debug.Assert(practice.HandsPlayedToday == 0, "Practice mode should not consume daily hands");
    }
}
