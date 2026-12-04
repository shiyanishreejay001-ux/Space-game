using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAcademyV2
{
    // One rocket skin: the four sprites the rocket is built from, its own flame set and the XP needed to unlock it.
    [Serializable]
    public class RocketSkin
    {
        public string title;
        public int unlockXP;
        public Sprite body, nose, finL, finR;
        public Rect bodyOpaque, noseOpaque;   // visible pixels inside each sprite rect (width 0 = use the whole rect)
        public float bodyDx, noseDx;          // manual horizontal nudge in rocket px (fixes sprites whose pivot shifts them)
        public Sprite[] flameSmall, flameBig;
    }

}
