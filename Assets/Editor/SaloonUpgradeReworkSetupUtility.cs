using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// One-click Editor utility that:
/// 1. Regenerates the reworked MerchantUpgradeData assets (including Upgrade_SecondFloor & Vintage Jukebox).
/// 2. Splits decorative and jukebox tiles out of Grid/Background2 into Decor_Lv1..3 & Jukebox_Lv1..2 tilemaps,
///    and creates Jukebox_Lv3 (PROP_7) on the 2nd floor.
/// 3. Assigns boarded-up/open stair sprites on Stair Left & Stair Right and locks Floor 2 initially.
/// 4. Wires all world references & upgradeDatabase on MerchantShopManager in the active scene.
/// </summary>
public static class SaloonUpgradeReworkSetupUtility
{
    private const string PROP_ASSET_PATH = "Assets/Sprites/PROP.ase";
    private const string STAIR_ASSET_PATH = "Assets/Sprites/Sprite-awdwdw2222.aseprite";
    private const string UPGRADES_DIR = "Assets/Data/MerchantUpgrades";

    private static readonly string[] UpgradeAssetOrder =
    {
        "Upgrade_Revolver.asset",
        "Upgrade_CupThrow.asset",
        "Upgrade_TableExpansion.asset",
        "Upgrade_SecondFloor.asset",
        "Upgrade_StandingSpots.asset",
        "Upgrade_UprightPiano.asset",
        "Upgrade_SaloonDecor.asset",
        "Upgrade_SteadyHands.asset",
        "Upgrade_BiggerTray.asset",
        "Upgrade_CowboyBoots.asset"
    };

    private static readonly HashSet<string> DecorLv1TileNames = new HashSet<string>
    {
        "RGD3TileMap_21",
        "RGD3TileMap_32",
        "PROPss_18",
        "RGD3TileMap_108",
        "RGD3TileMap_109"
    };

    private static readonly HashSet<string> DecorLv2TileNames = new HashSet<string>
    {
        "PROPss_8",
        "PROPss_9",
        "PROPss_10",
        "RGD3TileMap_22",
        "RGD3TileMap_110",
        "PROPss_15",
        "PROPss_16",
        "PROPss_17"
    };

    private static readonly HashSet<string> DecorLv3TileNames = new HashSet<string>
    {
        "RGD3TileMap_23",
        "RGD3TileMap_24",
        "PROPss_0",
        "PROPss_1",
        "PROPss_3",
        "PROPss_4",
        "PROPss_19",
        "PROPss_20",
        "PROPss_21"
    };

    private static readonly HashSet<string> JukeboxTileNames = new HashSet<string>
    {
        "PROPss_11",
        "PROPss_12",
        "PROPss_13",
        "PROPss_14"
    };

    [MenuItem("Tools/Saloon/Setup Reworked Saloon Upgrades & Split Decor")]
    public static void SetupReworkedSaloonUpgrades()
    {
        MerchantUpgradeAssetGenerator.GenerateAllMerchantUpgrades();

        GameObject gridGo = GameObject.Find("Grid");
        if (gridGo == null)
        {
            Debug.LogError("[SaloonUpgradeReworkSetupUtility] Could not find 'Grid' in the active scene.");
            return;
        }

        Transform bg2Transform = gridGo.transform.Find("Background2");
        if (bg2Transform == null)
        {
            Debug.LogError("[SaloonUpgradeReworkSetupUtility] Could not find 'Grid/Background2' in the active scene.");
            return;
        }

        Tilemap bg2Tilemap = bg2Transform.GetComponent<Tilemap>();
        TilemapRenderer bg2Renderer = bg2Transform.GetComponent<TilemapRenderer>();
        if (bg2Tilemap == null || bg2Renderer == null)
        {
            Debug.LogError("[SaloonUpgradeReworkSetupUtility] 'Grid/Background2' is missing Tilemap or TilemapRenderer.");
            return;
        }

        Tilemap decorLv1 = GetOrCreateSiblingTilemap(gridGo.transform, bg2Transform, bg2Renderer, "Decor_Lv1");
        Tilemap decorLv2 = GetOrCreateSiblingTilemap(gridGo.transform, bg2Transform, bg2Renderer, "Decor_Lv2");
        Tilemap decorLv3 = GetOrCreateSiblingTilemap(gridGo.transform, bg2Transform, bg2Renderer, "Decor_Lv3");
        Tilemap jukeboxLv1 = GetOrCreateSiblingTilemap(gridGo.transform, bg2Transform, bg2Renderer, "Jukebox_Lv1");
        Tilemap jukeboxLv2 = GetOrCreateSiblingTilemap(gridGo.transform, bg2Transform, bg2Renderer, "Jukebox_Lv2");

        int movedDecor1 = 0;
        int movedDecor2 = 0;
        int movedDecor3 = 0;
        int movedJuke1 = 0;
        int movedJuke2 = 0;

        Undo.RecordObject(bg2Tilemap, "Split Saloon Decor & Jukeboxes");
        Undo.RecordObject(decorLv1, "Split Saloon Decor Lv1");
        Undo.RecordObject(decorLv2, "Split Saloon Decor Lv2");
        Undo.RecordObject(decorLv3, "Split Saloon Decor Lv3");
        Undo.RecordObject(jukeboxLv1, "Split Jukebox Lv1");
        Undo.RecordObject(jukeboxLv2, "Split Jukebox Lv2");

        bg2Tilemap.CompressBounds();
        BoundsInt bounds = bg2Tilemap.cellBounds;
        foreach (Vector3Int cell in bounds.allPositionsWithin)
        {
            TileBase tile = bg2Tilemap.GetTile(cell);
            if (tile == null) continue;

            Tilemap dest = ResolveTargetTilemap(tile, cell.x, decorLv1, decorLv2, decorLv3, jukeboxLv1, jukeboxLv2);
            if (dest == null) continue;

            MoveTile(bg2Tilemap, dest, cell, tile);
            if (dest == decorLv1) movedDecor1++;
            else if (dest == decorLv2) movedDecor2++;
            else if (dest == decorLv3) movedDecor3++;
            else if (dest == jukeboxLv1) movedJuke1++;
            else if (dest == jukeboxLv2) movedJuke2++;
        }

        Sprite jukeboxPropSprite = LoadNamedSprite(PROP_ASSET_PATH, "PROP_7");
        GameObject jukeboxLv3Go = GetOrCreateFloor2Jukebox(gridGo.transform, bg2Renderer, jukeboxPropSprite);

        decorLv1.gameObject.SetActive(false);
        decorLv2.gameObject.SetActive(false);
        decorLv3.gameObject.SetActive(false);
        jukeboxLv1.gameObject.SetActive(false);
        jukeboxLv2.gameObject.SetActive(false);
        if (jukeboxLv3Go != null) jukeboxLv3Go.SetActive(false);

        StairTeleportZone[] lockedStairs = SetupGroundStairBarricades();
        WireMerchantShopManager(
            lockedStairs,
            decorLv1.gameObject,
            decorLv2.gameObject,
            decorLv3.gameObject,
            jukeboxLv1.gameObject,
            jukeboxLv2.gameObject,
            jukeboxLv3Go);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log(
            $"[SaloonUpgradeReworkSetupUtility] Setup complete! Moved tiles -> Decor_Lv1: {movedDecor1}, Decor_Lv2: {movedDecor2}, Decor_Lv3: {movedDecor3}, Jukebox_Lv1: {movedJuke1}, Jukebox_Lv2: {movedJuke2}. Wired Floor 2 stairs & MerchantShopManager.");
    }

    private static Tilemap GetOrCreateSiblingTilemap(
        Transform gridTransform,
        Transform bg2Transform,
        TilemapRenderer bg2Renderer,
        string objectName)
    {
        Transform existing = gridTransform.Find(objectName);
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject(objectName, typeof(Tilemap), typeof(TilemapRenderer));
            Undo.RegisterCreatedObjectUndo(go, "Create " + objectName);
            go.transform.SetParent(gridTransform, false);
            go.transform.localPosition = bg2Transform.localPosition;
            go.transform.localRotation = bg2Transform.localRotation;
            go.transform.localScale = bg2Transform.localScale;
        }

        Tilemap tm = go.GetComponent<Tilemap>();
        if (tm == null) tm = Undo.AddComponent<Tilemap>(go);

        TilemapRenderer tr = go.GetComponent<TilemapRenderer>();
        if (tr == null) tr = Undo.AddComponent<TilemapRenderer>(go);
        tr.sharedMaterial = bg2Renderer.sharedMaterial;
        tr.sortingLayerID = bg2Renderer.sortingLayerID;
        tr.sortingOrder = bg2Renderer.sortingOrder;
        return tm;
    }

    private static Tilemap ResolveTargetTilemap(
        TileBase tile,
        int cellX,
        Tilemap decorLv1,
        Tilemap decorLv2,
        Tilemap decorLv3,
        Tilemap jukeboxLv1,
        Tilemap jukeboxLv2)
    {
        string tileName = tile.name;
        string spriteName = (tile is Tile stdTile && stdTile.sprite != null) ? stdTile.sprite.name : null;

        if (MatchesAny(tileName, spriteName, DecorLv1TileNames)) return decorLv1;
        if (MatchesAny(tileName, spriteName, DecorLv2TileNames)) return decorLv2;
        if (MatchesAny(tileName, spriteName, DecorLv3TileNames)) return decorLv3;
        if (MatchesAny(tileName, spriteName, JukeboxTileNames))
        {
            return cellX < 0 ? jukeboxLv1 : jukeboxLv2;
        }
        return null;
    }

    private static bool MatchesAny(string tileName, string spriteName, HashSet<string> set)
    {
        if (!string.IsNullOrEmpty(tileName) && set.Contains(tileName)) return true;
        if (!string.IsNullOrEmpty(spriteName) && set.Contains(spriteName)) return true;
        return false;
    }

    private static void MoveTile(Tilemap source, Tilemap dest, Vector3Int cell, TileBase tile)
    {
        Matrix4x4 mat = source.GetTransformMatrix(cell);
        Color col = source.GetColor(cell);
        TileFlags flags = source.GetTileFlags(cell);

        dest.SetTile(cell, tile);
        dest.SetTileFlags(cell, flags);
        dest.SetTransformMatrix(cell, mat);
        dest.SetColor(cell, col);
        source.SetTile(cell, null);
    }

    private static GameObject GetOrCreateFloor2Jukebox(
        Transform gridTransform,
        TilemapRenderer bg2Renderer,
        Sprite propSprite)
    {
        Transform existing = gridTransform.Find("Jukebox_Lv3");
        bool createdNew = existing == null;
        GameObject go = createdNew ? new GameObject("Jukebox_Lv3", typeof(SpriteRenderer)) : existing.gameObject;
        if (createdNew)
        {
            Undo.RegisterCreatedObjectUndo(go, "Create Jukebox_Lv3");
            go.transform.SetParent(gridTransform, false);
        }

        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(go);

        Undo.RecordObject(sr, "Configure Jukebox_Lv3");
        if (propSprite != null)
        {
            sr.sprite = propSprite;
        }
        else
        {
            Debug.LogWarning("[SaloonUpgradeReworkSetupUtility] Could not find sprite 'PROP_7' in " + PROP_ASSET_PATH);
        }

        sr.sharedMaterial = bg2Renderer.sharedMaterial;
        sr.sortingLayerID = bg2Renderer.sortingLayerID;
        sr.sortingOrder = bg2Renderer.sortingOrder;

        if (createdNew)
        {
            float bottomOffset = propSprite != null ? propSprite.bounds.min.y : -0.5f;
            go.transform.position = new Vector3(0f, 3.4f - bottomOffset, 0f);
        }

        return go;
    }

    private static StairTeleportZone[] SetupGroundStairBarricades()
    {
        Sprite lockedSprite = LoadNamedSprite(STAIR_ASSET_PATH, "Sprite-awdwdw2222_0");
        Sprite unlockedSprite = LoadNamedSprite(STAIR_ASSET_PATH, "Sprite-awdwdw2222_11");

        if (lockedSprite == null || unlockedSprite == null)
        {
            Debug.LogWarning(
                $"[SaloonUpgradeReworkSetupUtility] Missing stair sprite in {STAIR_ASSET_PATH} (locked={(lockedSprite != null)}, unlocked={(unlockedSprite != null)}).");
        }

        List<StairTeleportZone> found = new List<StairTeleportZone>();
        StairTeleportZone[] allStairs = Object.FindObjectsByType<StairTeleportZone>(FindObjectsInactive.Include);
        for (int i = 0; i < allStairs.Length; i++)
        {
            StairTeleportZone stair = allStairs[i];
            if (stair == null) continue;

            string nm = stair.gameObject.name;
            if (nm != "Stair Left" && nm != "Stair Right") continue;

            found.Add(stair);
            SerializedObject so = new SerializedObject(stair);
            SerializedProperty lockedProp = so.FindProperty("isLocked");
            SerializedProperty unlockedSprProp = so.FindProperty("unlockedStairSprite");
            SerializedProperty lockedSprProp = so.FindProperty("lockedBarricadeSprite");

            if (lockedProp != null) lockedProp.boolValue = true;
            if (unlockedSprProp != null && unlockedSprite != null) unlockedSprProp.objectReferenceValue = unlockedSprite;
            if (lockedSprProp != null && lockedSprite != null) lockedSprProp.objectReferenceValue = lockedSprite;
            so.ApplyModifiedProperties();

            SpriteRenderer sr = stair.GetComponent<SpriteRenderer>();
            if (sr != null && lockedSprite != null)
            {
                Undo.RecordObject(sr, "Set Boarded Stair Sprite");
                sr.sprite = lockedSprite;
            }
        }

        if (found.Count < 2)
        {
            Debug.LogWarning($"[SaloonUpgradeReworkSetupUtility] Expected 'Stair Left' and 'Stair Right', found {found.Count}.");
        }

        return found.ToArray();
    }

    private static void WireMerchantShopManager(
        StairTeleportZone[] stairs,
        GameObject decor1,
        GameObject decor2,
        GameObject decor3,
        GameObject juke1,
        GameObject juke2,
        GameObject juke3)
    {
        MerchantShopManager manager = Object.FindAnyObjectByType<MerchantShopManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            Debug.LogError("[SaloonUpgradeReworkSetupUtility] Could not find MerchantShopManager in active scene.");
            return;
        }

        SerializedObject so = new SerializedObject(manager);

        SerializedProperty dbProp = so.FindProperty("upgradeDatabase");
        if (dbProp != null && dbProp.isArray)
        {
            List<MerchantUpgradeData> loadedUpgrades = new List<MerchantUpgradeData>();
            for (int i = 0; i < UpgradeAssetOrder.Length; i++)
            {
                string path = $"{UPGRADES_DIR}/{UpgradeAssetOrder[i]}";
                MerchantUpgradeData data = AssetDatabase.LoadAssetAtPath<MerchantUpgradeData>(path);
                if (data != null) loadedUpgrades.Add(data);
                else Debug.LogWarning("[SaloonUpgradeReworkSetupUtility] Missing upgrade asset: " + path);
            }

            dbProp.arraySize = loadedUpgrades.Count;
            for (int i = 0; i < loadedUpgrades.Count; i++)
            {
                dbProp.GetArrayElementAtIndex(i).objectReferenceValue = loadedUpgrades[i];
            }
        }

        SerializedProperty stairsProp = so.FindProperty("secondFloorStairs");
        if (stairsProp != null && stairsProp.isArray)
        {
            stairsProp.arraySize = stairs != null ? stairs.Length : 0;
            for (int i = 0; i < stairsProp.arraySize; i++)
            {
                stairsProp.GetArrayElementAtIndex(i).objectReferenceValue = stairs[i];
            }
        }

        AssignObjectProperty(so, "saloonDecorLv1", decor1);
        AssignObjectProperty(so, "saloonDecorLv2", decor2);
        AssignObjectProperty(so, "saloonDecorLv3", decor3);
        AssignObjectProperty(so, "jukeboxLv1", juke1);
        AssignObjectProperty(so, "jukeboxLv2", juke2);
        AssignObjectProperty(so, "jukeboxLv3", juke3);

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(manager);
    }

    private static void AssignObjectProperty(SerializedObject so, string propName, Object obj)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null)
        {
            prop.objectReferenceValue = obj;
        }
    }

    private static Sprite LoadNamedSprite(string assetPath, string spriteName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null) return null;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s && s.name == spriteName)
            {
                return s;
            }
        }
        return null;
    }
}
