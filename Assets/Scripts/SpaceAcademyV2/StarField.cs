using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceAcademyV2
{
    // Twinkling / drifting background stars
    // ---------------------------------------------------------------------
    public class StarField : MonoBehaviour
    {
        public int count = 80;
        public Vector2 area = new Vector2(1920, 1080);
        RectTransform[] stars;
        Image[] imgs;
        float[] speed, phase, baseAlpha;

        void Start()
        {
            stars = new RectTransform[count];
            imgs = new Image[count];
            speed = new float[count]; phase = new float[count]; baseAlpha = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("star", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
                rt.pivot = new Vector2(0.5f, 0.5f);
                float s = UnityEngine.Random.Range(2f, 6f);
                rt.sizeDelta = new Vector2(s, s);
                rt.anchoredPosition = new Vector2(UnityEngine.Random.Range(0f, area.x), UnityEngine.Random.Range(0f, area.y));
                var im = go.GetComponent<Image>();
                im.sprite = Art.Circle; im.raycastTarget = false;
                imgs[i] = im; stars[i] = rt;
                speed[i] = s * 2.5f;
                phase[i] = UnityEngine.Random.Range(0f, 6.28f);
                baseAlpha[i] = UnityEngine.Random.Range(0.35f, 0.95f);
                im.color = new Color(0.85f, 0.95f, 1f, baseAlpha[i]);
            }
        }

        void Update()
        {
            if (stars == null) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < count; i++)
            {
                var p = stars[i].anchoredPosition;
                p.x -= speed[i] * dt;
                if (p.x < -10f) { p.x = area.x + 10f; p.y = UnityEngine.Random.Range(0f, area.y); }
                stars[i].anchoredPosition = p;
                var c = imgs[i].color;
                c.a = baseAlpha[i] * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 2f + phase[i]));
                imgs[i].color = c;
            }
        }
    }
}
