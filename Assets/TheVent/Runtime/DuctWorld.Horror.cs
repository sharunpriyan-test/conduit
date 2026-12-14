using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        internal Transform BuildRungHand(Transform owner)
        {
            Transform hand = Group("Pale hand on the ladder", owner, Vector3.zero, Quaternion.identity);
            Oval("Palm", hand, new Vector3(0, .009f, -.027f), new Vector3(.105f, .15f, .066f), cadaverSkin);
            CharacterLimb("Wrinkled wet sleeve", hand, new Vector3(-.041f, -.233f, -.018f), new Vector3(.086f, .25f, .096f), fabric, false)
                .localRotation = Quaternion.Euler(0, 0, -11);
            FormedCase("Stitched sleeve cuff", hand, new Vector3(-.014f, -.083f, -.018f), new Vector3(.079f, .037f, .057f), strapCloth)
                .localRotation = Quaternion.Euler(0, 0, -11);
            for (int finger = 0; finger < 4; finger++)
            {
                float x = finger * .025f - .037f;
                float height = .078f + (finger % 3) * .011f;
                Oval("Curl over rung", hand, new Vector3(x, height, -.006f), new Vector3(.022f, .057f, .042f), cadaverSkin);
                Oval("Finger tip", hand, new Vector3(x, height - .01f, .019f), new Vector3(.021f, .039f, .024f), finger == 1 ? flesh : cadaverSkin);
                Oval("Uneven fingernail", hand, new Vector3(x, height - .017f, .031f), new Vector3(.012f, .020f, .004f), bone);
            }
            Oval("Thumb", hand, new Vector3(.054f, .014f, .005f), new Vector3(.040f, .079f, .045f), cadaverSkin)
                .localRotation = Quaternion.Euler(0, 0, -27);
            hand.gameObject.SetActive(false);
            return hand;
        }

        internal Transform BuildRowanBadge(Transform owner)
        {
            Transform badge = Group("Rowan's sliding badge", owner, Vector3.zero, Quaternion.identity);
            FormedCase("Rounded badge laminate", badge, Vector3.zero, new Vector3(.214f, .138f, .013f), bone);
            Box("Maintenance stripe", badge, new Vector3(0, .058f, -.009f), new Vector3(.215f, .025f, .004f), warning, Quaternion.identity);
            Box("Badge clip slot", badge, new Vector3(-.081f, .056f, -.012f), new Vector3(.019f, .006f, .004f), asphalt, Quaternion.identity);
            Text(badge, "ROWAN", Vector3.back * .013f, asphalt.color, .167f, .062f);
            Text(badge, "MAINT", new Vector3(.06f, -.042f, -.014f), asphalt.color, .075f, .018f);
            badge.gameObject.SetActive(false);
            return badge;
        }
    }
}
