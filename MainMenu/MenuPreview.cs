using System;
using System.Collections.Generic;

using BondedCompanion.Companion;

using HarmonyLib;

using SoftReferenceableAssets;

using TMPro;

using UnityEngine;

namespace BondedCompanion.MainMenu;

/// <summary>
/// The main menu: the character select screen shows the character's companion idling beside them, and the world list
/// names the character's pets at home in each world.
/// </summary>
/// <remarks>
/// At the menu the game hasn't loaded creature prefabs. They are in its asset bundles, but its asset loader only
/// indexes them when told to before it first loads anything, so <see cref="PrepareAssets"/> runs from the plugin's
/// Awake. The companion is then loaded by its asset path, copied, and stripped down to its model and animator.
/// </remarks>
internal static class MenuPreview
{
    private const string CharactersFolder = "Assets/Characters/";

    /// <summary>Asset IDs of creature prefabs by lower-case prefab name, read once.</summary>
    private static Dictionary<string, AssetID> _creatures;

    /// <summary>Prefabs loaded for the menu, kept loaded for the session (the game needs them in the world anyway).</summary>
    private static readonly Dictionary<string, GameObject> Loaded = [];

    private static bool _assetsReady;
    private static GameObject _pet;
    private static int _previewId;

    /// <summary>
    /// Before the game loads anything: asks its asset loader to index every asset, so creature prefabs can be loaded
    /// at the menu. Too late once it has loaded something, in which case the menu shows no pet.
    /// </summary>
    public static void PrepareAssets()
    {
        object loader = AccessTools.Field(typeof(Runtime), "s_assetLoader")?.GetValue(null);
        if (loader != null)
        {
            BondedCompanionPlugin._log.LogWarning(
                "The game's assets were indexed before this mod loaded, so the character select screen won't show your companion.");
            return;
        }

        Runtime.MakeAllAssetsLoadable();
        _assetsReady = true;
    }

    /// <summary>After the menu built its character preview: the companion appears beside it.</summary>
    public static void AfterSetupPreview(FejdStartup menu)
    {
        Clear();
        Player preview = menu.GetPreviewPlayer();
        CompanionRecord record = preview != null ? CompanionRecord.Load(preview) : null;
        if (!_assetsReady || record == null || string.IsNullOrEmpty(record.Prefab))
        {
            return;
        }

        int id = ++_previewId;
        Transform point = menu.m_characterPreviewPoint;
        LoadPrefab(record.Prefab, prefab =>
        {
            // Another character may have been chosen while it loaded.
            if (id == _previewId && prefab != null && point != null)
            {
                _pet = Spawn(prefab, point);
            }
        });
    }

    public static void Clear()
    {
        _previewId++;
        if (_pet != null)
        {
            UnityEngine.Object.Destroy(_pet);
            _pet = null;
        }
    }

    /// <summary>After the menu filled in its world list: each world names the character's pets at home there.</summary>
    public static void AfterUpdateWorldList(FejdStartup menu)
    {
        Player preview = menu.GetPreviewPlayer();
        List<CompanionRecord> pets = preview != null ? PetRoster.Read(preview) : [];
        for (int i = 0; i < menu.m_worlds.Count && i < menu.m_worldListElements.Count; i++)
        {
            TMP_Text modifiers = menu.m_worldListElements[i].transform.Find("modifiers")?.GetComponent<TMP_Text>();
            if (modifiers == null)
            {
                continue;
            }

            List<string> names = [];
            foreach (CompanionRecord pet in pets)
            {
                if (pet.HomeWorld == menu.m_worlds[i].m_uid)
                {
                    names.Add(pet.Name.Length > 0 ? pet.Name : Species(pet.Prefab));
                }
            }

            if (names.Count > 0)
            {
                string home = Localization.instance.Localize("$bondedcompanion_menu_home", string.Join(", ", names));
                modifiers.text = (modifiers.text.Length > 0 ? modifiers.text + "  " : "") + "<color=#f29aa8>" + home + "</color>";
            }
        }
    }

    private static string Species(string prefab)
    {
        return prefab.Length > 0 ? prefab : "?";
    }

    /// <summary>Loads a creature prefab by name from the game's bundles, then calls back (with null if it can't).</summary>
    private static void LoadPrefab(string name, Action<GameObject> done)
    {
        string key = name.ToLowerInvariant();
        if (Loaded.TryGetValue(key, out GameObject cached) && cached != null)
        {
            done(cached);
            return;
        }

        if (!Creatures().TryGetValue(key, out AssetID assetId))
        {
            BondedCompanionPlugin._log.LogWarning($"No model found for {name}, so the character select screen won't show it.");
            done(null);
            return;
        }

        SoftReference<GameObject> reference = new(assetId);
        reference.LoadAsync((_, result) =>
        {
            GameObject prefab = result == LoadResult.Succeeded ? reference.Asset : null;
            if (prefab != null)
            {
                Loaded[key] = prefab;
            }
            else
            {
                BondedCompanionPlugin._log.LogWarning($"Couldn't load the model for {name} ({result}).");
            }

            done(prefab);
        });
    }

    private static Dictionary<string, AssetID> Creatures()
    {
        if (_creatures != null)
        {
            return _creatures;
        }

        _creatures = [];
        foreach (KeyValuePair<string, AssetID> entry in Runtime.GetAllAssetPathsInBundleMappedToAssetID())
        {
            string path = entry.Key;
            if (path.StartsWith(CharactersFolder, StringComparison.OrdinalIgnoreCase)
                && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                string file = path.Substring(path.LastIndexOf('/') + 1);
                _creatures[file.Substring(0, file.Length - ".prefab".Length).ToLowerInvariant()] = entry.Value;
            }
        }

        return _creatures;
    }

    /// <summary>
    /// A copy of the creature with only its model and animator, standing beside the character and turned a little
    /// towards them. It's made inside an inactive holder, so none of the creature's scripts ever start.
    /// </summary>
    private static GameObject Spawn(GameObject prefab, Transform point)
    {
        GameObject holder = new("BondedCompanion_MenuPet");
        holder.SetActive(false);
        GameObject pet = UnityEngine.Object.Instantiate(prefab, holder.transform);
        float reach = Reach(pet);
        Strip(pet);

        Vector3 side = point.right * (1.3f + reach);
        holder.transform.SetPositionAndRotation(point.position + side + (point.forward * -0.3f * reach),
            point.rotation * Quaternion.Euler(0f, -35f, 0f));
        pet.transform.localPosition = Vector3.zero;
        pet.transform.localRotation = Quaternion.identity;
        foreach (Animator animator in pet.GetComponentsInChildren<Animator>(true))
        {
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        holder.SetActive(true);
        return holder;
    }

    /// <summary>How far the body reaches from its middle: its capsule's radius, or half its length when it lies along the body.</summary>
    private static float Reach(GameObject pet)
    {
        CapsuleCollider capsule = pet.GetComponent<CapsuleCollider>();
        if (capsule == null)
        {
            return 0.5f;
        }

        float scale = pet.transform.lossyScale.x;
        return (capsule.direction == 1 ? capsule.radius : Mathf.Max(capsule.radius, capsule.height * 0.5f)) * scale;
    }

    /// <summary>Removes every script, collider and rigidbody, leaving the model and its animator.</summary>
    private static void Strip(GameObject pet)
    {
        // Scripts that need others are usually added after them, so going backwards removes dependants first.
        MonoBehaviour[] scripts = pet.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = scripts.Length - 1; i >= 0; i--)
        {
            UnityEngine.Object.DestroyImmediate(scripts[i]);
        }

        foreach (Collider collider in pet.GetComponentsInChildren<Collider>(true))
        {
            UnityEngine.Object.DestroyImmediate(collider);
        }

        foreach (Rigidbody body in pet.GetComponentsInChildren<Rigidbody>(true))
        {
            UnityEngine.Object.DestroyImmediate(body);
        }
    }
}
