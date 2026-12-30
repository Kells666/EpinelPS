using EpinelPS.Database;

namespace EpinelPS.Utils;

/// <summary>
/// The client does not draw synchro slots 1 to 5 (after the device upgrade they belong to the five standard characters),
/// so before the upgrade nobody should be placed there.
/// </summary>
public static class SynchroSlotHelper
{
    public const int HiddenSlots = 5;

    private static SynchroSlot AddSlot(User user)
    {
        SynchroSlot slot = new() { Slot = Math.Max(HiddenSlots, user.SynchroSlots.Max(x => x.Slot)) + 1 };
        user.SynchroSlots.Add(slot);
        return slot;
    }

    /// <summary>First empty slot the player can see, or null.</summary>
    public static SynchroSlot? FirstFreeVisible(User user) =>
        user.SynchroSlots.Where(x => x.Slot > HiddenSlots && x.CharacterSerialNumber == 0).MinBy(x => x.Slot);

    /// <summary>Moves characters out of the hidden slots into visible ones, adding one slot for each. Returns true if anything changed.</summary>
    public static bool MoveHiddenRow(User user)
    {
        if (user.SynchroDeviceUpgraded || user.SynchroSlots.Count == 0) return false;
        bool changed = false;

        while (user.SynchroSlots.Count(x => x.Slot > HiddenSlots) < HiddenSlots)
        {
            AddSlot(user);
            changed = true;
        }

        List<SynchroSlot> filled = [.. user.SynchroSlots.Where(x => x.Slot <= HiddenSlots && x.CharacterSerialNumber != 0).OrderBy(x => x.Slot)];
        foreach (SynchroSlot _ in filled) AddSlot(user);
        foreach (SynchroSlot slot in filled)
        {
            FirstFreeVisible(user)!.CharacterSerialNumber = slot.CharacterSerialNumber;
            slot.CharacterSerialNumber = 0;
            changed = true;
        }
        return changed;
    }
}
