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
        LoadPrefab(record.Prefab, prefab =>
        {
            // Another character may have been chosen while it loaded.
            if (id == _previewId && prefab != null && menu != null)
            {
                _pet = Spawn(prefab, menu);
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
            List<string> names = [];
            foreach (CompanionRecord pet in pets)
            {
                if (pet.HomeWorld == menu.m_worlds[i].m_uid)
                {
                    names.Add(pet.Name.Length > 0 ? pet.Name : Species(pet.Prefab));
                }
            }

            ShowHomePets(menu, menu.m_worldListElements[i], names);
        }
    }

    /// <summary>
    /// After the world's name, a short "(3 pets)"; hovering the row lists them. Long text would shrink the row's
    /// auto-sized columns.
    /// </summary>
    private static void ShowHomePets(FejdStartup menu, GameObject row, List<string> names)
    {
        TMP_Text name = row.transform.Find("name")?.GetComponent<TMP_Text>();
        UITooltip tooltip = row.GetComponent<UITooltip>();
        bool ours = tooltip != null && OurTooltips.Contains(tooltip);
        if (names.Count == 0)
        {
            // Rows are reused when the list changes; a row's tooltip from another world goes.
            if (ours)
            {
                _ = OurTooltips.Remove(tooltip);
                UnityEngine.Object.Destroy(tooltip);
            }

            return;
        }

        string count = Localization.instance.Localize(names.Count == 1 ? "$bondedcompanion_menu_pet" : "$bondedcompanion_menu_pets",
            names.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (name != null)
        {
            name.text += " <color=#f29aa8>(" + count + ")</color>";
        }

        GameObject prefab = TooltipPrefab(menu);
        if (prefab == null)
        {
            return;
        }

        if (tooltip != null && !ours)
        {
            // The row already has a tooltip of its own: leave it.
            return;
        }

        if (tooltip == null)
        {
            tooltip = row.AddComponent<UITooltip>();
            _ = OurTooltips.Add(tooltip);
        }

        tooltip.m_tooltipPrefab = prefab;
        tooltip.Set(Localization.instance.Localize("$bondedcompanion_menu_home_topic"), string.Join(", ", names));
    }

    /// <summary>Tooltips this mod added to world rows.</summary>
    private static readonly HashSet<UITooltip> OurTooltips = [];

    /// <summary>The tooltip look the menu's own tooltips use.</summary>
    private static GameObject TooltipPrefab(FejdStartup menu)
    {
        foreach (UITooltip tooltip in menu.GetComponentsInChildren<UITooltip>(true))
        {
            if (tooltip.m_tooltipPrefab != null)
            {
                return tooltip.m_tooltipPrefab;
            }
        }

        return null;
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
    /// A copy of the creature with only its model and animator, made inside an inactive holder so none of the
    /// creature's scripts ever start, then placed by <see cref="Place"/>.
    /// </summary>
    private static GameObject Spawn(GameObject prefab, FejdStartup menu)
    {
        GameObject holder = new("BondedCompanion_MenuPet");
        holder.SetActive(false);
        GameObject pet = UnityEngine.Object.Instantiate(prefab, holder.transform);
        Strip(pet);
        pet.transform.localPosition = Vector3.zero;
        pet.transform.localRotation = Quaternion.identity;
        foreach (Animator animator in pet.GetComponentsInChildren<Animator>(true))
        {
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // In the world the creature's own script takes the animation's movement; without it Unity would move the
            // model itself, and some (lox, asksvin) sink into the ground.
            animator.applyRootMotion = false;
        }

        // Bounds are only known once it's active; nothing of the creature's is left to start.
        holder.SetActive(true);
        Bounds body = Measure(pet);
        _ = Looks.TryGetValue(prefab.name, out (float Size, float Lift) look);
        Place(holder.transform, body.size.y, Mathf.Max(body.size.x, body.size.z), Mathf.Min(body.size.x, body.size.z),
            look.Size > 0f ? look.Size : 1f, look.Lift, menu);
        return holder;
    }

    /// <summary>
    /// Stands the pet on the open side of the screen, right of the character (the fire is on the left), seen from where
    /// the character select camera stops, at the character's depth: further back there are stumps and a slope. A
    /// creature much taller than the character (lox, moose) is shrunk to <see cref="MaxHeight"/> times their height, and
    /// a long one (asksvin) to <see cref="MaxLength"/>, so it's still big but fits the clearing, clear of the character
    /// and the camera. Its feet (the model's origin, for every pet) go on the highest ground under its body, so a slope
    /// doesn't swallow part of it. It faces the camera, and turns a little towards the character.
    /// </summary>
    private static void Place(Transform pet, float height, float length, float width, float size, float lift, FejdStartup menu)
    {
        float fit = Mathf.Min(1f, CharacterHeight * MaxHeight / Mathf.Max(height, 0.01f), MaxLength / Mathf.Max(length, 0.01f));
        float scale = Mathf.Min(1f, fit * size);
        pet.localScale = Vector3.one * scale;

        Transform point = menu.m_characterPreviewPoint;
        Transform eye = menu.m_cameraMarkerCharacter;
        Camera camera = menu.m_mainCamera != null ? menu.m_mainCamera.GetComponent<Camera>() : null;
        if (eye == null || camera == null)
        {
            pet.SetPositionAndRotation(point.position - (point.right * 1.8f), point.rotation);
            return;
        }

        // As deep in front of the camera as the character stands.
        float depth = Vector3.Dot(point.position - eye.position, eye.forward);

        // The spot at that depth on the line through the right part of the screen.
        float tan = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        Vector3 local = new(((2f * ScreenX) - 1f) * tan * aspect, 0f, 1f);
        Vector3 spot = eye.position + (eye.rotation * local * depth);
        Vector3 toCamera = eye.position - spot;
        toCamera.y = 0f;
        Quaternion facing = toCamera.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCamera) : point.rotation;
        Quaternion rotation = facing * Quaternion.Euler(0f, TurnToCharacter, 0f);

        // The middle and the four ends of its body.
        Vector3 along = rotation * Vector3.forward * (length * scale * 0.5f);
        Vector3 across = rotation * Vector3.right * (width * scale * 0.5f);
        float ground = float.MinValue;
        foreach (Vector3 offset in new[] { Vector3.zero, along, -along, across, -across })
        {
            ground = Mathf.Max(ground, GroundAt(spot + offset, point.position.y));
        }

        spot.y = ground + lift;
        pet.SetPositionAndRotation(spot, rotation);
    }

    /// <summary>
    /// Per species, from looking at the menu in game: how much bigger than the fitted size it's shown, and how far it's
    /// raised, in metres. The lox and asksvin have broad, low bodies that the clearing's grass and ferns hid once they
    /// were shrunk to fit; they may go a little off screen instead. The wolf's legs sank into the same ferns.
    /// </summary>
    private static readonly Dictionary<string, (float Size, float Lift)> Looks = new()
    {
        ["Lox"] = (1.4f, 0.4f),
        ["Asksvin"] = (1.4f, 0.4f),
        ["Moose"] = (1.2f, 0f),
        ["Wolf"] = (1f, 0.2f),
    };

    /// <summary>The character is about this tall.</summary>
    private const float CharacterHeight = 1.9f;

    /// <summary>The tallest a pet is shown, as a multiple of the character's height.</summary>
    private const float MaxHeight = 1.3f;

    /// <summary>The longest a pet is shown, nose to tail, in metres: a little longer than a wolf.</summary>
    private const float MaxLength = 2.2f;

    /// <summary>Where across the screen the pet stands, from 0 (left) to 1 (right).</summary>
    private const float ScreenX = 0.8f;

    /// <summary>How far it turns from facing the camera towards the character, in degrees.</summary>
    private const float TurnToCharacter = -35f;

    /// <summary>
    /// The ground under a spot: of everything straight below and above it, the surface nearest the character's own
    /// height, so tree tops and rocks don't count. The character's height when there's nothing.
    /// </summary>
    private static float GroundAt(Vector3 spot, float characterY)
    {
        float best = characterY;
        float bestGap = MaxGroundGap;
        foreach (RaycastHit hit in Physics.RaycastAll(spot + (Vector3.up * 20f), Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
        {
            float gap = Mathf.Abs(hit.point.y - characterY);
            if (gap < bestGap)
            {
                best = hit.point.y;
                bestGap = gap;
            }
        }

        return best;
    }

    /// <summary>The furthest the ground under the pet can be above or below the character's feet.</summary>
    private const float MaxGroundGap = 1.5f;

    /// <summary>The model's size from its renderers, standing as it was made (facing +z, before turning or scaling).</summary>
    private static Bounds Measure(GameObject pet)
    {
        bool any = false;
        Bounds bounds = default;
        foreach (Renderer renderer in pet.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is SkinnedMeshRenderer or MeshRenderer)
            {
                if (any)
                {
                    bounds.Encapsulate(renderer.bounds);
                }
                else
                {
                    bounds = renderer.bounds;
                    any = true;
                }
            }
        }

        return any ? bounds : new Bounds(Vector3.zero, new Vector3(1f, CharacterHeight, 1f));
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
