#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Editor utility for 16-PPU pixel-perfect alignment in Scene View.
/// Works across Move/Rect/Global/Local modes and compensates for odd sprite sizes and Tilemap origins.
/// </summary>
[InitializeOnLoad]
public static class PixelSnapUtility
{
    private const float PixelsPerUnit = 16f;
    private const float PixelSize = 1f / PixelsPerUnit;

    private const string PrefAutoSnap = "RapidGD.PixelSnap.AutoSnapOnDrag";
    private const string PrefAlignToTilemap = "RapidGD.PixelSnap.AlignToTilemap";

    private const string MenuSnapSelected = "RapidGD/Pixel Snap/Snap Selected Now &#s";
    private const string MenuAutoSnap = "RapidGD/Pixel Snap/Auto Snap On Drag";
    private const string MenuAlignTilemap = "RapidGD/Pixel Snap/Align To Tilemap Origin";
    private const string MenuFixUnityGrid = "RapidGD/Pixel Snap/Fix Unity Grid Snap (16 PPU)";

    private static readonly Dictionary<Transform, Vector3> s_DragStartPositions = new Dictionary<Transform, Vector3>();
    private static bool s_WasDragging;

    public static bool AutoSnapEnabled
    {
        get => EditorPrefs.GetBool(PrefAutoSnap, true);
        set => EditorPrefs.SetBool(PrefAutoSnap, value);
    }

    public static bool AlignToTilemapEnabled
    {
        get => EditorPrefs.GetBool(PrefAlignToTilemap, true);
        set => EditorPrefs.SetBool(PrefAlignToTilemap, value);
    }

    static PixelSnapUtility()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        SceneView.duringSceneGui += OnSceneGUI;
    }

    [MenuItem(MenuSnapSelected, false, 1)]
    private static void SnapSelectedMenu()
    {
        SnapTransforms(GetSnappableSelection());
    }

    [MenuItem(MenuSnapSelected, true)]
    private static bool ValidateSnapSelectedMenu()
    {
        return GetSnappableSelection().Count > 0;
    }

    [MenuItem(MenuAutoSnap, false, 20)]
    private static void ToggleAutoSnapMenu()
    {
        AutoSnapEnabled = !AutoSnapEnabled;
        s_DragStartPositions.Clear();
        s_WasDragging = false;
    }

    [MenuItem(MenuAutoSnap, true)]
    private static bool ValidateAutoSnapMenu()
    {
        Menu.SetChecked(MenuAutoSnap, AutoSnapEnabled);
        return true;
    }

    [MenuItem(MenuAlignTilemap, false, 21)]
    private static void ToggleAlignTilemapMenu()
    {
        AlignToTilemapEnabled = !AlignToTilemapEnabled;
    }

    [MenuItem(MenuAlignTilemap, true)]
    private static bool ValidateAlignTilemapMenu()
    {
        Menu.SetChecked(MenuAlignTilemap, AlignToTilemapEnabled);
        return true;
    }

    [MenuItem(MenuFixUnityGrid, false, 40)]
    private static void FixUnityGridSnapMenu()
    {
        Vector3 pixelGrid = new Vector3(PixelSize, PixelSize, PixelSize);
        EditorSnapSettings.gridSize = pixelGrid;
        EditorSnapSettings.move = pixelGrid;
        EditorSnapSettings.gridSnapEnabled = true;
        Tools.pivotRotation = PivotRotation.Global;
        Tools.current = Tool.Move;
        SceneView.RepaintAll();
        Debug.Log("[PixelSnapUtility] Restored Global + Move Tool and 16-PPU Unity Grid Snap (0.0625).");
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        if (Application.isPlaying || !AutoSnapEnabled) return;

        Event e = Event.current;
        if (e == null) return;

        if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
        {
            SnapshotSelectedPositions();
            s_WasDragging = false;
        }
        else if (e.type == EventType.MouseDrag && e.button == 0 && !e.alt)
        {
            if (s_DragStartPositions.Count > 0)
            {
                s_WasDragging = true;
            }
        }
        else if ((e.type == EventType.MouseUp || e.rawType == EventType.MouseUp) && e.button == 0)
        {
            if (s_WasDragging && s_DragStartPositions.Count > 0)
            {
                List<Transform> moved = CollectMovedTransforms();
                if (moved.Count > 0)
                {
                    SnapTransforms(moved);
                }
            }

            s_DragStartPositions.Clear();
            s_WasDragging = false;
        }
    }

    private static void SnapshotSelectedPositions()
    {
        s_DragStartPositions.Clear();
        List<Transform> selected = GetSnappableSelection();
        for (int i = 0; i < selected.Count; i++)
        {
            Transform t = selected[i];
            s_DragStartPositions[t] = t.position;
        }
    }

    private static List<Transform> CollectMovedTransforms()
    {
        List<Transform> moved = new List<Transform>(s_DragStartPositions.Count);
        foreach (KeyValuePair<Transform, Vector3> kv in s_DragStartPositions)
        {
            Transform t = kv.Key;
            if (t == null) continue;
            if ((t.position - kv.Value).sqrMagnitude > 1e-8f)
            {
                moved.Add(t);
            }
        }
        return moved;
    }

    private static List<Transform> GetSnappableSelection()
    {
        Transform[] raw = Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable);
        List<Transform> result = new List<Transform>(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            Transform t = raw[i];
            if (t == null || t is RectTransform) continue;
            if (!t.gameObject.scene.IsValid() || EditorUtility.IsPersistent(t)) continue;
            if (t.GetComponent<Grid>() != null || t.GetComponent<Tilemap>() != null) continue;
            result.Add(t);
        }
        return result;
    }

    private static Vector2 GetGridOrigin()
    {
        if (!AlignToTilemapEnabled) return Vector2.zero;

        Tilemap[] tilemaps = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);
        if (tilemaps == null || tilemaps.Length == 0) return Vector2.zero;

        Tilemap best = null;
        for (int i = 0; i < tilemaps.Length; i++)
        {
            Tilemap tm = tilemaps[i];
            if (tm == null) continue;
            if (best == null) best = tm;
            if (Mathf.Abs(tm.transform.position.x) < 1e-4f)
            {
                best = tm;
                break;
            }
        }

        if (best == null) return Vector2.zero;
        Vector3 refPos = best.transform.position;
        return new Vector2(PositiveMod(refPos.x, PixelSize), PositiveMod(refPos.y, PixelSize));
    }

    private static void SnapTransforms(List<Transform> transforms)
    {
        if (transforms == null || transforms.Count == 0) return;

        Vector2 origin = GetGridOrigin();
        Undo.RecordObjects(transforms.ToArray(), "Snap To 16-PPU Pixel Grid");

        bool anyChanged = false;
        HashSet<Transform> snappedSet = new HashSet<Transform>();
        List<Bounds> dirtySpriteBounds = new List<Bounds>();

        for (int i = 0; i < transforms.Count; i++)
        {
            Transform t = transforms[i];
            if (t == null) continue;

            Vector3 snapped = ComputeSnappedWorldPosition(t, origin);
            if ((snapped - t.position).sqrMagnitude > 1e-10f)
            {
                t.position = snapped;
                EditorUtility.SetDirty(t);
                anyChanged = true;
            }

            snappedSet.Add(t);
            SpriteRenderer sr = t.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                dirtySpriteBounds.Add(sr.bounds);
            }
        }

        RefreshAffectedSunbeams(snappedSet, dirtySpriteBounds);
        if (anyChanged)
        {
            SceneView.RepaintAll();
        }
    }

    private static Vector3 ComputeSnappedWorldPosition(Transform t, Vector2 origin)
    {
        Vector3 pos = t.position;
        Vector3 scale = t.lossyScale;

        if (t.GetComponent<SaloonWindowSunbeam>() != null)
        {
            float halfW = Mathf.Abs(scale.x) * 0.5f;
            float halfH = Mathf.Abs(scale.y) * 0.5f;
            float snappedX = SnapAxis(pos.x - halfW, origin.x) + halfW;
            float snappedY = SnapAxis(pos.y - halfH, origin.y) + halfH;
            return new Vector3(snappedX, snappedY, pos.z);
        }

        if (t.TryGetComponent<SpriteRenderer>(out SpriteRenderer sr) && sr.sprite != null)
        {
            Sprite s = sr.sprite;
            float sppu = s.pixelsPerUnit > 0f ? s.pixelsPerUnit : PixelsPerUnit;
            float pivotPxX = sr.flipX ? (s.rect.width - s.pivot.x) : s.pivot.x;
            float pivotPxY = sr.flipY ? (s.rect.height - s.pivot.y) : s.pivot.y;
            float offsetX = (pivotPxX / sppu) * Mathf.Abs(scale.x);
            float offsetY = (pivotPxY / sppu) * Mathf.Abs(scale.y);

            float snappedX = SnapAxis(pos.x - offsetX, origin.x) + offsetX;
            float snappedY = SnapAxis(pos.y - offsetY, origin.y) + offsetY;
            return new Vector3(snappedX, snappedY, pos.z);
        }

        return new Vector3(SnapAxis(pos.x, origin.x), SnapAxis(pos.y, origin.y), pos.z);
    }

    private static void RefreshAffectedSunbeams(HashSet<Transform> snappedSet, List<Bounds> dirtySpriteBounds)
    {
        SaloonWindowSunbeam[] beams = Object.FindObjectsByType<SaloonWindowSunbeam>(FindObjectsInactive.Exclude);
        if (beams == null || beams.Length == 0) return;

        for (int i = 0; i < beams.Length; i++)
        {
            SaloonWindowSunbeam beam = beams[i];
            if (beam == null) continue;

            bool needsRefresh = snappedSet.Contains(beam.transform);
            if (!needsRefresh && dirtySpriteBounds.Count > 0)
            {
                Renderer beamRenderer = beam.GetComponent<Renderer>();
                if (beamRenderer != null)
                {
                    Bounds beamBounds = beamRenderer.bounds;
                    for (int b = 0; b < dirtySpriteBounds.Count; b++)
                    {
                        if (beamBounds.Intersects(dirtySpriteBounds[b]))
                        {
                            needsRefresh = true;
                            break;
                        }
                    }
                }
            }

            if (needsRefresh)
            {
                beam.RefreshBeam(rebakeStatic: true);
            }
        }
    }

    private static float SnapAxis(float value, float phase)
    {
        return phase + Mathf.Round((value - phase) * PixelsPerUnit) / PixelsPerUnit;
    }

    private static float PositiveMod(float value, float period)
    {
        float m = value % period;
        return m < 0f ? m + period : m;
    }
}
#endif
