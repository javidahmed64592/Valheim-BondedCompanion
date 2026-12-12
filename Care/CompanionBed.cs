using System.Collections.Generic;

using BondedCompanion.Companion;

using UnityEngine;

namespace BondedCompanion.Care;

/// <summary>
/// On a companion bed piece: which kind of companion it's for, who claimed it, and the list of loaded beds. A
/// character claims a free bed with E, and E again gives it up. Their pets at home live around their claimed beds, and
/// any pet sleeps in a bed that isn't claimed by someone else and that no other pet is using.
/// </summary>
internal sealed class CompanionBed : MonoBehaviour, Hoverable, Interactable
{
    private const string ClaimRpc = "BondedCompanion_ClaimBed";

    /// <summary>A pet counts as using a bed when its reserved bed is within this distance of the bed's centre.</summary>
    private const float SameBed = 0.5f;

    private static readonly int ClaimedByKey = "bondedcompanion_bed_owner".GetStableHashCode();
    private static readonly int ClaimedNameKey = "bondedcompanion_bed_owner_name".GetStableHashCode();

    /// <summary>
    /// A lasting id for the bed. Moving a bed (BetterHammer's move makes a new bed with the old one's data) changes its
    /// network id and position but keeps this, so a pet that was told to stay on it, or picked it to sleep in, finds it
    /// again where it went.
    /// </summary>
    private static readonly int IdKey = "bondedcompanion_bed_id".GetStableHashCode();

    private static readonly List<CompanionBed> Loaded = [];

    /// <summary>The prefab name of the creature this bed is for, e.g. "Wolf".</summary>
    public string Species = "";

    /// <summary>Half the bed's shorter side in metres, set when the piece is made.</summary>
    public float HalfSize;

    private ZNetView _nview;
    private Piece _piece;

    /// <summary>
    /// How close to the bed's centre a companion must be to lie on it: anywhere on the bed, and never less than the
    /// 1.5 m a staying companion keeps to its spot.
    /// </summary>
    public float Reach => Mathf.Max(1.6f, HalfSize + 0.3f);

    /// <summary>The player ID of the character who claimed the bed; 0 when it's free.</summary>
    public long ClaimedBy => IsValid ? _nview.GetZDO().GetLong(ClaimedByKey) : 0L;

    public string ClaimedName => IsValid ? _nview.GetZDO().GetString(ClaimedNameKey) : "";

    /// <summary>The bed's lasting id; "" until the bed's owner has given it one.</summary>
    public string Id
    {
        get
        {
            if (!IsValid)
            {
                return "";
            }

            ZDO zdo = _nview.GetZDO();
            string id = zdo.GetString(IdKey);
            if (id.Length == 0 && _nview.IsOwner())
            {
                id = System.Guid.NewGuid().ToString("N");
                zdo.Set(IdKey, id);
            }

            return id;
        }
    }

    /// <summary>A placed bed (not the building ghost, which has no network object).</summary>
    private bool IsValid => _nview != null && _nview.IsValid();

    public bool IsFor(string species)
    {
        return IsValid && string.Equals(Species, species, System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the bed has a roof over it, as the player's rested needs.</summary>
    public bool IsSheltered()
    {
        return Cover.IsUnderRoof(transform.position + (Vector3.up * 0.5f));
    }

    /// <summary>
    /// Whether a loaded pet other than <paramref name="pet"/> is using or heading for this bed. With
    /// <paramref name="keeping"/>, for a pet that already picked it: only a pet that comes first counts, so when two
    /// pets picked the same bed at once, exactly one of them gives way.
    /// </summary>
    public bool IsInUse(ZDO pet, bool keeping = false)
    {
        foreach (Character character in Character.GetAllCharacters())
        {
            ZDO other = character.m_nview != null && character.m_nview.IsValid() ? character.m_nview.GetZDO() : null;
            if (other == null || other == pet || !CompanionZdo.IsCompanion(other) || (keeping && !ComesFirst(other.m_uid, pet.m_uid)))
            {
                continue;
            }

            Vector3 bed = CompanionZdo.Bed(other);
            if (bed != Vector3.zero && Vector3.Distance(bed, transform.position) < SameBed)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ComesFirst(ZDOID a, ZDOID b)
    {
        return a.UserID != b.UserID ? a.UserID < b.UserID : a.ID < b.ID;
    }

    /// <summary>The bed for this kind of companion under <paramref name="position"/>, if it's lying on one.</summary>
    public static CompanionBed Under(Vector3 position, string species)
    {
        foreach (CompanionBed bed in Loaded)
        {
            if (bed != null && bed.IsFor(species) && Utils.DistanceXZ(bed.transform.position, position) <= bed.Reach
                && Mathf.Abs(bed.transform.position.y - position.y) < 1.5f)
            {
                return bed;
            }
        }

        return null;
    }

    /// <summary>The loaded bed at <paramref name="position"/>, e.g. a pet's reserved bed.</summary>
    public static CompanionBed At(Vector3 position)
    {
        foreach (CompanionBed bed in Loaded)
        {
            if (bed != null && bed.IsValid && Vector3.Distance(bed.transform.position, position) < SameBed)
            {
                return bed;
            }
        }

        return null;
    }

    /// <summary>
    /// The loaded bed with this lasting id, wherever it is now; null if none. Of copies with the same id, the one
    /// nearest <paramref name="near"/>.
    /// </summary>
    public static CompanionBed WithId(string id, Vector3 near)
    {
        CompanionBed nearest = null;
        float best = float.MaxValue;
        foreach (CompanionBed bed in Loaded)
        {
            if (bed == null || bed.Id != id)
            {
                continue;
            }

            float distance = Vector3.Distance(bed.transform.position, near);
            if (distance < best)
            {
                best = distance;
                nearest = bed;
            }
        }

        return nearest;
    }

    /// <summary>
    /// The nearest bed within <paramref name="range"/> of <paramref name="near"/> that <paramref name="owner"/>
    /// claimed for this kind of pet: where a pet at home lives, or where a follower can be left.
    /// </summary>
    public static CompanionBed NearestClaimed(Vector3 near, string species, long owner, float range)
    {
        CompanionBed nearest = null;
        float best = range;
        foreach (CompanionBed bed in Loaded)
        {
            if (bed == null || !bed.IsFor(species) || bed.ClaimedBy != owner)
            {
                continue;
            }

            float distance = Vector3.Distance(bed.transform.position, near);
            if (distance < best)
            {
                best = distance;
                nearest = bed;
            }
        }

        return nearest;
    }

    /// <summary>
    /// Like <see cref="NearestClaimed"/>, but from the network data this client knows, so it also finds beds that
    /// aren't loaded here, e.g. the one a follower left far away stands at. Returns false when there's none.
    /// </summary>
    public static bool NearestClaimedAnywhere(Vector3 near, string species, long owner, float range, out Vector3 position)
    {
        // A loaded bed is found without looking through every object.
        CompanionBed loaded = NearestClaimed(near, species, owner, range);
        if (loaded != null)
        {
            position = loaded.transform.position;
            return true;
        }

        int prefab = Prefabs.BedPrefabs.PrefabName(species).GetStableHashCode();
        position = Vector3.zero;
        float best = range;
        foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values)
        {
            if (zdo.GetPrefab() != prefab || zdo.GetLong(ClaimedByKey) != owner)
            {
                continue;
            }

            float distance = Vector3.Distance(zdo.GetPosition(), near);
            if (distance < best)
            {
                best = distance;
                position = zdo.GetPosition();
            }
        }

        return best < range;
    }

    /// <summary>
    /// A bed for <paramref name="pet"/> to sleep in: the nearest one within <paramref name="range"/> that isn't claimed
    /// by another character and that no other pet is using. Beds its owner claimed come first, then free ones. With
    /// <paramref name="sheltered"/>, only beds under a roof.
    /// </summary>
    public static CompanionBed FindFree(ZDO pet, Vector3 near, float range, bool sheltered)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(pet.GetPrefab());
        if (prefab == null)
        {
            return null;
        }

        long owner = CompanionZdo.Owner(pet);
        CompanionBed claimed = null;
        CompanionBed free = null;
        float bestClaimed = range;
        float bestFree = range;
        foreach (CompanionBed bed in Loaded)
        {
            if (bed == null || !bed.IsFor(prefab.name))
            {
                continue;
            }

            long claimedBy = bed.ClaimedBy;
            bool mine = claimedBy == owner;
            float distance = Vector3.Distance(bed.transform.position, near);
            if ((claimedBy != 0L && !mine) || distance >= (mine ? bestClaimed : bestFree)
                || (sheltered && !bed.IsSheltered()) || bed.IsInUse(pet))
            {
                continue;
            }

            if (mine)
            {
                bestClaimed = distance;
                claimed = bed;
            }
            else
            {
                bestFree = distance;
                free = bed;
            }
        }

        return claimed ?? free;
    }

    public string GetHoverText()
    {
        if (!IsValid)
        {
            return "";
        }

        Player player = Player.m_localPlayer;
        long claimedBy = ClaimedBy;
        string text = GetHoverName() + "\n" + (claimedBy == 0L
            ? "$bondedcompanion_bed_free"
            : Localization.instance.Localize("$bondedcompanion_bed_claimed", ClaimedName));
        if (claimedBy == 0L || (player != null && claimedBy == player.GetPlayerID()))
        {
            text += "\n[<color=yellow><b>$KEY_Use</b></color>] "
                + (claimedBy == 0L ? "$bondedcompanion_bed_claim" : "$bondedcompanion_bed_unclaim");
        }

        return Localization.instance.Localize(text);
    }

    public string GetHoverName()
    {
        return _piece != null ? Localization.instance.Localize(_piece.m_name) : "";
    }

    public float GetHoverOffset()
    {
        return 0f;
    }

    /// <summary>E claims a free bed for the character, or gives up their own claim.</summary>
    public bool Interact(Humanoid user, bool hold, bool alt)
    {
        if (hold || user is not Player player || !IsValid)
        {
            return false;
        }

        long claimedBy = ClaimedBy;
        if (claimedBy != 0L && claimedBy != player.GetPlayerID())
        {
            player.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize("$bondedcompanion_bed_taken", ClaimedName));
            return false;
        }

        _nview.InvokeRPC(ClaimRpc, player.GetPlayerID(), player.GetPlayerName());
        player.Message(MessageHud.MessageType.Center,
            claimedBy == 0L ? "$bondedcompanion_bed_claimed_msg" : "$bondedcompanion_bed_unclaimed_msg");
        return true;
    }

    public bool UseItem(Humanoid user, ItemDrop.ItemData item)
    {
        return false;
    }

    /// <summary>On the bed's owner: claims it when it's free, or frees it when its claimer asks again.</summary>
    private void RPC_Claim(long _, long playerId, string name)
    {
        if (!_nview.IsOwner())
        {
            return;
        }

        ZDO zdo = _nview.GetZDO();
        long claimedBy = zdo.GetLong(ClaimedByKey);
        if (claimedBy == playerId)
        {
            zdo.Set(ClaimedByKey, 0L);
            zdo.Set(ClaimedNameKey, "");
        }
        else if (claimedBy == 0L)
        {
            zdo.Set(ClaimedByKey, playerId);
            zdo.Set(ClaimedNameKey, name);
        }
    }

    private void Awake()
    {
        _nview = GetComponent<ZNetView>();
        _piece = GetComponent<Piece>();
        if (_nview != null && _nview.GetZDO() != null)
        {
            _nview.Register<long, string>(ClaimRpc, RPC_Claim);
            _ = Id;
        }
    }

    private void OnEnable()
    {
        Loaded.Add(this);
    }

    private void OnDisable()
    {
        _ = Loaded.Remove(this);
    }
}
