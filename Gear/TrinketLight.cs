using UnityEngine;

namespace BondedCompanion.Gear;

/// <summary>
/// Shows a pet's trinket: a pet wearing a light, such as the Dvergr circlet, gives that light from its head. Runs on
/// every client for the pets loaded there, from each pet's network data. The light is a copy of the helmet's own light
/// object, so whatever other mods put on it comes along, such as Dvergr Headlamp's brightness, which it reads from the
/// pet it's on.
/// </summary>
internal static class TrinketLight
{
    private const string ChildName = "BondedCompanion_Trinket";
    private const float CheckInterval = 1f;

    private static float _nextCheck;

    /// <summary>Each frame for the local player: once a second, matches each loaded pet's light to its trinket.</summary>
    public static void Update()
    {
        if (Time.time < _nextCheck)
        {
            return;
        }

        _nextCheck = Time.time + CheckInterval;
        foreach (Character character in Character.GetAllCharacters())
        {
            ZNetView nview = character.m_nview;
            if (nview == null || !nview.IsValid() || character.IsPlayer())
            {
                continue;
            }

            Show(character, PetGear.Get(nview.GetZDO(), GearSlot.Trinket));
        }
    }

    private static void Show(Character character, string trinket)
    {
        Transform shown = character.transform.Find(ChildName);
        if (shown != null && shown.name == ChildName && shown.TryGetComponent(out TrinketTag tag) && tag.Prefab == trinket)
        {
            return;
        }

        if (shown != null)
        {
            Object.Destroy(shown.gameObject);
        }

        GameObject item = PetGear.ItemPrefab(trinket);
        Light source = item != null ? item.GetComponentInChildren<Light>(includeInactive: true) : null;
        if (source == null)
        {
            return;
        }

        GameObject child = Object.Instantiate(source.gameObject, character.transform, false);
        child.name = ChildName;
        child.transform.localPosition = Vector3.up * (character.GetHeight() * 0.9f);
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;
        child.SetActive(true);
        child.AddComponent<TrinketTag>().Prefab = trinket;
    }

    /// <summary>Which trinket a pet's light was made for.</summary>
    private sealed class TrinketTag : MonoBehaviour
    {
        public string Prefab = "";
    }
}
