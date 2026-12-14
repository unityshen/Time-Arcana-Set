using HarmonyLib;

namespace ChaosFlame
{
    // Native spellBooks is indexed by local seat. Echo actors have their own combat IDs.
    [HarmonyPatch(typeof(PlayerRoomUI),"IsUsingSpellBook")]
    internal static class SpellBookContact
    {
        private static bool Prefix(Player __0, SpellBookUI[] ___spellBooks,ref bool __result)
        {
            if(__0!=null && !TimeClone.IsClone(__0) && ___spellBooks!=null && __0.playerID>=0 &&
               __0.playerID<___spellBooks.Length && ___spellBooks[__0.playerID]!=null)return true;
            __result=true;
            return false;
        }
    }
}
