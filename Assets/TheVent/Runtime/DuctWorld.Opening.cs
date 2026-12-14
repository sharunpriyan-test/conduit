using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private PlayerAvatar.Skin playerSkin, victimSkin;

        internal PlayerAvatar BuildPlayerAvatar(Transform owner, bool firstPerson = false)
        {
            PlayerAvatar.Skin skin = firstPerson
                ? playerSkin ??= new PlayerAvatar.Skin("Subject", "Supplied FBX player body")
                : victimSkin ??= new PlayerAvatar.Skin("Woman", "Dragged victim body");
            return new PlayerAvatar(owner, skin, firstPerson);
        }
    }
}
