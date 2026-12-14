using UnityEngine;

public static class PixelArtSpriteFactory2D
{
    private static Sprite[] cachedExplosionFrames;
    private static Sprite[] cachedChispaFrames;
    private static Sprite[] cachedDroneFrames;
    private static Sprite[] cachedGearFrames;
    private static Sprite[] cachedFanFrames;
    private static Sprite cachedCrateSprite;

    public static void SpawnPixelExplosion(Vector3 worldPos, float scale = 1.6f, Color? tint = null)
    {
        Sprite[] frames = GetExplosionFrames();
        GameObject obj = new GameObject("PixelExplosionFX");
        obj.transform.position = worldPos;
        obj.transform.localScale = Vector3.one * scale;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 32;
        if (tint.HasValue) sr.color = tint.Value;

        PixelFrameAnimator2D anim = obj.AddComponent<PixelFrameAnimator2D>();
        anim.Initialize(frames, fps: 16f, shouldLoop: false, destroyWhenDone: true);
    }

    public static Sprite[] GetExplosionFrames()
    {
        if (cachedExplosionFrames != null) return cachedExplosionFrames;

        const int count = 6;
        const int size = 32;
        cachedExplosionFrames = new Sprite[count];

        Color outline = new Color(0.14f, 0.06f, 0.05f, 1f);
        Color red = new Color(0.95f, 0.24f, 0.12f, 1f);
        Color orange = new Color(1f, 0.56f, 0.12f, 1f);
        Color yellow = new Color(1f, 0.92f, 0.42f, 1f);
        Color smoke = new Color(0.28f, 0.26f, 0.30f, 0.85f);

        for (int f = 0; f < count; f++)
        {
            Texture2D tex = CreateBlankPixelTexture(size, size);
            float p = f / (float)(count - 1);
            float outerR = Mathf.Lerp(5f, 14.5f, Mathf.Sin(Mathf.Clamp01(p * 1.25f) * Mathf.PI * 0.5f));
            float holeR = f >= 3 ? Mathf.Lerp(0f, 9.5f, (f - 2) / 3f) : 0f;
            Vector2 center = new Vector2(15.5f, 15.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Dithering pixelado angular
                    float angle = Mathf.Atan2(y - center.y, x - center.x);
                    float jag = ((Mathf.FloorToInt((angle + Mathf.PI) * 4f) + f) % 2 == 0) ? 1.3f : -0.8f;
                    float dist = Vector2.Distance(new Vector2(x, y), center) + jag;

                    if (dist <= outerR && dist >= holeR)
                    {
                        Color c;
                        if (f >= 4)
                        {
                            c = ((x + y) % 2 == 0) ? smoke : red;
                        }
                        else if (dist < outerR * 0.42f)
                        {
                            c = Color.white;
                        }
                        else if (dist < outerR * 0.68f)
                        {
                            c = yellow;
                        }
                        else if (dist < outerR * 0.86f)
                        {
                            c = orange;
                        }
                        else
                        {
                            c = dist > outerR - 1.2f ? outline : red;
                        }
                        tex.SetPixel(x, y, c);
                    }
                }
            }

            tex.Apply();
            cachedExplosionFrames[f] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 12f);
        }

        return cachedExplosionFrames;
    }

    public static Sprite[] GetChispaCompanionFrames()
    {
        if (cachedChispaFrames != null) return cachedChispaFrames;

        const int count = 4;
        const int size = 24;
        cachedChispaFrames = new Sprite[count];

        Color outline = new Color(0.07f, 0.09f, 0.12f, 1f);
        Color shell = new Color(0.92f, 0.50f, 0.14f, 1f);
        Color trim = new Color(0.24f, 0.28f, 0.36f, 1f);
        Color screen = new Color(0.08f, 0.12f, 0.16f, 1f);
        Color cyanEye = new Color(0.26f, 0.96f, 1f, 1f);

        for (int f = 0; f < count; f++)
        {
            Texture2D tex = CreateBlankPixelTexture(size, size);
            int bobY = (f == 1 || f == 2) ? 1 : 0;

            // Cuerpo redondeado pixel-art (x: 5..18, y: 7..18)
            for (int y = 7; y <= 18; y++)
            {
                for (int x = 5; x <= 18; x++)
                {
                    bool corner = (x == 5 || x == 18) && (y == 7 || y == 18);
                    if (corner) continue;

                    int py = y + bobY;
                    bool border = x == 5 || x == 18 || y == 7 || y == 18;
                    if (border)
                    {
                        tex.SetPixel(x, py, outline);
                    }
                    else if (x >= 8 && x <= 16 && y >= 10 && y <= 15)
                    {
                        // Pantalla LED con ojitos animados
                        bool blink = f == 3 && y == 13;
                        bool eyePixel = !blink && ((x == 10 || x == 14) && (y == 12 || y == 13));
                        tex.SetPixel(x, py, eyePixel ? cyanEye : screen);
                    }
                    else
                    {
                        tex.SetPixel(x, py, y >= 16 ? shell : (y <= 9 ? trim : shell));
                    }
                }
            }

            // Antena superior
            tex.SetPixel(11, 19 + bobY, outline);
            tex.SetPixel(11, 20 + bobY, cyanEye);

            // Llama propulsora inferior animada frame a frame
            int flameLen = (f % 2 == 0) ? 3 : 5;
            for (int fy = 0; fy < flameLen; fy++)
            {
                int py = 6 + bobY - fy;
                if (py >= 0)
                {
                    Color fc = fy < 2 ? cyanEye : new Color(1f, 0.55f, 0.14f, 1f);
                    tex.SetPixel(11, py, fc);
                    if (fy < 2) tex.SetPixel(12, py, fc);
                }
            }

            tex.Apply();
            cachedChispaFrames[f] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 12f);
        }

        return cachedChispaFrames;
    }

    public static Sprite[] GetAnimatedDroneFrames()
    {
        if (cachedDroneFrames != null) return cachedDroneFrames;

        const int count = 4;
        const int w = 32;
        const int h = 24;
        cachedDroneFrames = new Sprite[count];

        Color outline = new Color(0.06f, 0.07f, 0.10f, 1f);
        Color armor = new Color(0.24f, 0.28f, 0.36f, 1f);
        Color dark = new Color(0.14f, 0.16f, 0.21f, 1f);
        Color redEye = new Color(1f, 0.18f, 0.16f, 1f);
        Color jet = new Color(1f, 0.52f, 0.12f, 1f);

        for (int f = 0; f < count; f++)
        {
            Texture2D tex = CreateBlankPixelTexture(w, h);

            // Rotores superiores alternando ancho por frame
            int rotorHalf = (f % 2 == 0) ? 11 : 6;
            for (int rx = 16 - rotorHalf; rx <= 16 + rotorHalf; rx++)
            {
                tex.SetPixel(rx, 20, rx % 2 == 0 ? Color.white : armor);
            }
            tex.SetPixel(15, 18, outline);
            tex.SetPixel(16, 18, outline);
            tex.SetPixel(15, 19, armor);
            tex.SetPixel(16, 19, armor);

            // Chasis pixelado central
            for (int y = 7; y <= 17; y++)
            {
                for (int x = 6; x <= 25; x++)
                {
                    if ((x == 6 || x == 25) && (y == 7 || y == 17)) continue;
                    bool isBorder = x == 6 || x == 25 || y == 7 || y == 17;
                    if (isBorder) tex.SetPixel(x, y, outline);
                    else if (y >= 11 && y <= 13 && x >= 17 && x <= 23) tex.SetPixel(x, y, redEye);
                    else tex.SetPixel(x, y, y > 12 ? armor : dark);
                }
            }

            // Toberas inferiores
            int jetLen = (f == 1 || f == 3) ? 4 : 2;
            for (int jy = 0; jy < jetLen; jy++)
            {
                if (6 - jy >= 0)
                {
                    tex.SetPixel(11, 6 - jy, jet);
                    tex.SetPixel(20, 6 - jy, jet);
                }
            }

            tex.Apply();
            cachedDroneFrames[f] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 8f);
        }

        return cachedDroneFrames;
    }

    public static Sprite[] GetSpinningScrapGearFrames()
    {
        if (cachedGearFrames != null) return cachedGearFrames;

        const int count = 4;
        const int size = 16;
        cachedGearFrames = new Sprite[count];

        Color outline = new Color(0.12f, 0.08f, 0.05f, 1f);
        Color brass = new Color(1f, 0.68f, 0.18f, 1f);
        Color shine = new Color(1f, 0.92f, 0.55f, 1f);

        for (int f = 0; f < count; f++)
        {
            Texture2D tex = CreateBlankPixelTexture(size, size);
            Vector2 c = new Vector2(7.5f, 7.5f);
            float phase = f * (Mathf.PI * 0.125f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    float ang = Mathf.Atan2(y - c.y, x - c.x) + phase;
                    bool tooth = Mathf.Cos(ang * 6f) > 0.25f;
                    float maxR = tooth ? 6.8f : 5.2f;

                    if (d >= 2.0f && d <= maxR)
                    {
                        bool edge = d > maxR - 1.0f || d < 2.8f;
                        tex.SetPixel(x, y, edge ? outline : (y > 8 ? shine : brass));
                    }
                }
            }

            tex.Apply();
            cachedGearFrames[f] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 12f);
        }

        return cachedGearFrames;
    }

    public static Sprite[] GetIndustrialFanFrames()
    {
        if (cachedFanFrames != null) return cachedFanFrames;

        const int count = 4;
        const int size = 32;
        cachedFanFrames = new Sprite[count];

        Color frameCol = new Color(0.18f, 0.21f, 0.27f, 1f);
        Color bladeCol = new Color(0.32f, 0.36f, 0.44f, 1f);
        Color hubCol = new Color(0.92f, 0.44f, 0.10f, 1f);

        for (int f = 0; f < count; f++)
        {
            Texture2D tex = CreateBlankPixelTexture(size, size);
            Vector2 c = new Vector2(15.5f, 15.5f);
            float rot = f * (Mathf.PI * 0.125f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d > 15f) continue;

                    if (d >= 13.2f)
                    {
                        tex.SetPixel(x, y, frameCol);
                    }
                    else if (d <= 3.2f)
                    {
                        tex.SetPixel(x, y, hubCol);
                    }
                    else
                    {
                        float ang = Mathf.Atan2(y - c.y, x - c.x) + rot;
                        if (Mathf.Sin(ang * 4f) > 0.15f)
                        {
                            tex.SetPixel(x, y, bladeCol);
                        }
                        else
                        {
                            tex.SetPixel(x, y, new Color(0.06f, 0.07f, 0.10f, 0.85f));
                        }
                    }
                }
            }

            tex.Apply();
            cachedFanFrames[f] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 8f);
        }

        return cachedFanFrames;
    }

    public static Sprite GetSupplyCrateSprite()
    {
        if (cachedCrateSprite != null) return cachedCrateSprite;

        const int size = 24;
        Texture2D tex = CreateBlankPixelTexture(size, size);
        Color outline = new Color(0.08f, 0.09f, 0.12f, 1f);
        Color steel = new Color(0.28f, 0.32f, 0.40f, 1f);
        Color inner = new Color(0.19f, 0.22f, 0.28f, 1f);
        Color orange = new Color(1f, 0.48f, 0.10f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool outerBorder = x == 0 || x == size - 1 || y == 0 || y == size - 1;
                bool frameBand = x <= 3 || x >= size - 4 || y <= 3 || y >= size - 4;
                bool diagBrace = Mathf.Abs(x - y) <= 1;
                bool centerCore = Mathf.Abs(x - 12) <= 2 && Mathf.Abs(y - 12) <= 2;

                if (outerBorder) tex.SetPixel(x, y, outline);
                else if (centerCore) tex.SetPixel(x, y, orange);
                else if (frameBand || diagBrace) tex.SetPixel(x, y, steel);
                else tex.SetPixel(x, y, inner);
            }
        }

        tex.Apply();
        cachedCrateSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 8f);
        return cachedCrateSprite;
    }

    private static Texture2D CreateBlankPixelTexture(int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] clear = new Color[width * height];
        for (int i = 0; i < clear.Length; i++) clear[i] = Color.clear;
        tex.SetPixels(clear);
        return tex;
    }
}
