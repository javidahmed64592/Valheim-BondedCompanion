using UnityEngine;

namespace BondedCompanion.Companion;

/// <summary>How the companion and its state are named in messages and hover text.</summary>
internal static class CompanionText
{
    /// <summary>The companion's given name, or its kind ("Wolf") when it has none.</summary>
    public static string Name(ZDO zdo, CompanionRecord record)
    {
        string name = zdo != null ? zdo.GetString(ZDOVars.s_tamedName) : record?.Name;
        if (!string.IsNullOrEmpty(name))
        {
            return name.RemoveRichTextTags();
        }

        GameObject prefab = zdo != null
            ? ZNetScene.instance.GetPrefab(zdo.GetPrefab())
            : ZNetScene.instance.GetPrefab(record?.Prefab ?? "");
        return prefab != null && prefab.TryGetComponent(out Character character)
            ? Localization.instance.Localize(character.m_name)
            : Localization.instance.Localize("$bondedcompanion_companion");
    }

    public static string Order(CompanionOrder order)
    {
        return "$bondedcompanion_order_" + order.ToString().ToLowerInvariant();
    }

    public static string Combat(CombatMode mode)
    {
        return "$bondedcompanion_mode_" + mode.ToString().ToLowerInvariant();
    }
}
