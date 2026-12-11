using System.Collections.Generic;

using BondedCompanion.Companion;
using BondedCompanion.Gear;

using UnityEngine;

namespace BondedCompanion.Roles;

/// <summary>
/// A forager following its owner gathers wild things that grow back (berries, mushrooms, flint, stones...) near them
/// into its pouch. Runs where the pet's AI runs, in place of following, while it has something to fetch.
/// </summary>
internal static class Scavenging
{
    /// <summary>Beyond its gathering range from its owner, a forager drops what it was going for and follows.</summary>
    private const float LeashMargin = 8f;

    /// <summary>How long a forager tries to reach one thing before giving up on it.</summary>
    private const float GiveUpSeconds = 8f;

    /// <summary>How long after giving up on something it leaves it alone.</summary>
    private const float IgnoreSeconds = 60f;

    /// <summary>How close it gets before picking, beyond its own size.</summary>
    private const float PickReach = 1.2f;

    private const float SearchInterval = 1f;

    private static readonly Collider[] Hits = new Collider[256];
    private static readonly Dictionary<ZDOID, Fetch> Fetching = [];
    private static readonly Dictionary<Pickable, float> Ignored = [];
    private static readonly HashSet<ZDOID> ToldFull = [];
    private static int _mask;

    /// <summary>
    /// Instead of following: walks to something to gather and picks it. Returns true when it's busy gathering and
    /// shouldn't follow this frame.
    /// </summary>
    public static bool Steer(BaseAI ai, ZDO zdo, GameObject owner, float dt)
    {
        if (RolePerks.ActiveRole(zdo) != PetRole.Forager || CompanionZdo.Order(zdo) != CompanionOrder.Follow)
        {
            Forget(zdo);
            return false;
        }

        float range = RolePerks.ForagerRange(zdo);
        return Gather(ai, zdo, owner.transform.position, range, range + LeashMargin, dt);
    }

    /// <summary>A forager at home stops looking for what it was going for.</summary>
    public static void Forget(ZDO zdo)
    {
        _ = Fetching.Remove(zdo.m_uid);
    }

    /// <summary>
    /// Walks to something to gather within <paramref name="range"/> of <paramref name="centre"/> and picks it into the
    /// pouch. Gives up on it when the pet gets further than <paramref name="leash"/> from the centre. Returns true while
    /// it's busy.
    /// </summary>
    public static bool Gather(BaseAI ai, ZDO zdo, Vector3 centre, float range, float leash, float dt)
    {
        ZDOID id = zdo.m_uid;
        if (!ai.TryGetComponent(out Character pet))
        {
            _ = Fetching.Remove(id);
            return false;
        }

        if (!Fetching.TryGetValue(id, out Fetch fetch))
        {
            fetch = new Fetch();
            Fetching[id] = fetch;
        }

        if (fetch.Target == null || !IsGatherable(fetch.Target) || Time.time - fetch.Since > GiveUpSeconds
            || Vector3.Distance(centre, pet.transform.position) > leash)
        {
            if (fetch.Target != null && fetch.Target && Time.time - fetch.Since > GiveUpSeconds)
            {
                Ignored[fetch.Target] = Time.time + IgnoreSeconds;
            }

            fetch.Target = null;
            if (Time.time < fetch.NextSearch)
            {
                return false;
            }

            fetch.NextSearch = Time.time + SearchInterval;
            fetch.Target = Find(pet, centre, range);
            fetch.Since = Time.time;
            if (fetch.Target == null)
            {
                return false;
            }
        }

        Vector3 spot = fetch.Target.transform.position;
        float distance = Utils.DistanceXZ(spot, pet.transform.position);
        if (distance <= pet.GetRadius() + PickReach)
        {
            Pick(pet, fetch.Target);
            fetch.Target = null;
            ai.StopMoving();
            return true;
        }

        _ = ai.MoveTo(dt, spot, 0f, run: distance > 6f);
        return true;
    }

    /// <summary>The nearest thing within range of the centre the forager could gather and has room for.</summary>
    private static Pickable Find(Character pet, Vector3 centre, float range)
    {
        if (Ignored.Count > 100)
        {
            List<Pickable> expired = [];
            foreach (KeyValuePair<Pickable, float> entry in Ignored)
            {
                if (entry.Key == null || Time.time >= entry.Value)
                {
                    expired.Add(entry.Key);
                }
            }

            expired.ForEach(key => Ignored.Remove(key));
        }

        // Mushrooms, flint and flowers are on the item layer, berry bushes on Default_small.
        if (_mask == 0)
        {
            _mask = LayerMask.GetMask("item", "Default_small", "Default", "piece_nonsolid");
        }

        int count = Physics.OverlapSphereNonAlloc(centre, range, Hits, _mask, QueryTriggerInteraction.Collide);
        Pickable best = null;
        float bestDistance = float.MaxValue;
        bool full = false;
        for (int i = 0; i < count; i++)
        {
            Pickable pickable = Hits[i].GetComponentInParent<Pickable>();
            if (pickable == null || pickable == best || !IsGatherable(pickable)
                || (Ignored.TryGetValue(pickable, out float until) && Time.time < until))
            {
                continue;
            }

            if (!Pouch.HasRoom(pet, pickable.m_itemPrefab))
            {
                full = true;
                continue;
            }

            float distance = Vector3.Distance(pickable.transform.position, pet.transform.position);
            if (distance < bestDistance)
            {
                best = pickable;
                bestDistance = distance;
            }
        }

        ZDOID id = pet.GetZDOID();
        if (best == null && full && ToldFull.Add(id))
        {
            Tell(pet, "$bondedcompanion_pouch_full");
        }
        else if (best != null)
        {
            _ = ToldFull.Remove(id);
        }

        return best;
    }

    /// <summary>Wild, grows back, ready, not stuck in tar and not watched over by anyone (like dvergr crates).</summary>
    private static bool IsGatherable(Pickable pickable)
    {
        if (pickable == null || pickable.m_nview == null || !pickable.m_nview.IsValid() || pickable.m_picked
            || pickable.m_enabled == 0 || pickable.m_respawnTimeMinutes <= 0f || pickable.m_aggravateRange > 0f
            || pickable.m_itemPrefab == null)
        {
            return false;
        }

        Floating floating = pickable.m_tarPreventsPicking ? pickable.GetComponent<Floating>() : null;
        return floating == null || !floating.IsInTar();
    }

    /// <summary>Picks it into the pouch, the amount vanilla would drop, and marks it picked for everyone.</summary>
    private static void Pick(Character pet, Pickable pickable)
    {
        int amount = pickable.m_dontScale
            ? pickable.m_amount
            : Mathf.Max(pickable.m_minAmountScaled, Game.instance.ScaleDrops(pickable.m_itemPrefab, pickable.m_amount));
        if (!Pouch.Add(pet, pickable.m_itemPrefab, amount))
        {
            return;
        }

        if (!pickable.m_extraDrops.IsEmpty())
        {
            foreach (ItemDrop.ItemData extra in pickable.m_extraDrops.GetDropListItems())
            {
                if (extra.m_dropPrefab != null && !Pouch.Add(pet, extra.m_dropPrefab, extra.m_stack))
                {
                    _ = ItemDrop.DropItem(extra, extra.m_stack, pickable.transform.position + Vector3.up, Quaternion.identity);
                }
            }
        }

        _ = pickable.m_pickEffector.Create(pickable.transform.position, Quaternion.identity);
        pickable.m_nview.InvokeRPC(ZNetView.Everybody, "RPC_SetPicked", true);
    }

    private static void Tell(Character pet, string token)
    {
        Player player = Player.m_localPlayer;
        ZNetView view = pet.m_nview;
        if (player != null && view != null && view.IsValid() && CompanionZdo.Owner(view.GetZDO()) == player.GetPlayerID())
        {
            player.Message(MessageHud.MessageType.TopLeft,
                Localization.instance.Localize(token, CompanionText.Name(view.GetZDO(), null)));
        }
    }

    private sealed class Fetch
    {
        public Pickable Target;
        public float Since;
        public float NextSearch;
    }
}
