using UnityEngine;

namespace DoubleMouse
{
    public static class ProceduralSprites
    {
        public static Sprite CreateStarSprite(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            const int numVertices = 10;
            var poly = new Vector2[numVertices];
            float outerR = 0.44f;
            float innerR = 0.21f;

            for (int i = 0; i < numVertices; i++)
            {
                float angle = Mathf.PI * 0.5f + i * (Mathf.PI / 5f);
                float r = (i % 2 == 0) ? outerR : innerR;
                poly[i] = new Vector2(0.5f + Mathf.Cos(angle) * r, 0.5f + Mathf.Sin(angle) * r);
            }

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    var p = new Vector2(px, py);
                    float dist = SignedDistancePolygon(p, poly);
                    // Slightly round the star corners for a friendly look matching the mockup
                    float alpha = Mathf.Clamp01(0.5f - (dist - 0.012f) / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateCrosshairSprite(int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float aa = 1.5f / size;
            float ringRadius = 0.26f;
            float ringHalfWidth = 0.038f;
            float tickHalfWidth = 0.032f;
            float tickMin = 0.14f;
            float tickMax = 0.45f;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float distCenter = Mathf.Sqrt(dx * dx + dy * dy);

                    // Ring SDF
                    float dRing = Mathf.Abs(distCenter - ringRadius) - ringHalfWidth;

                    // Horizontal & vertical crosshair bars (with gap at very center)
                    float ax = Mathf.Abs(dx);
                    float ay = Mathf.Abs(dy);

                    float dHoriz = Mathf.Max(
                        ay - tickHalfWidth,
                        Mathf.Max(tickMin - ax, ax - tickMax)
                    );
                    float dVert = Mathf.Max(
                        ax - tickHalfWidth,
                        Mathf.Max(tickMin - ay, ay - tickMax)
                    );

                    float d = Mathf.Min(dRing, Mathf.Min(dHoriz, dVert));
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateRoundedRectSprite(int size = 96, int radius = 18)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float r = radius;
            float half = size * 0.5f;
            float innerHalf = half - r;

            for (int y = 0; y < size; y++)
            {
                float py = Mathf.Abs((y + 0.5f) - half);
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs((x + 0.5f) - half);
                    float qx = Mathf.Max(px - innerHalf, 0f);
                    float qy = Mathf.Max(py - innerHalf, 0f);
                    float dist = Mathf.Sqrt(qx * qx + qy * qy) - r;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            var border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        public static Sprite CreateCircleSprite(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float aa = 1.5f / size;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - 0.46f;
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateRingSprite(int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(r - 0.40f) - 0.045f;
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateThickRingSprite(int size = 160, float innerR = 0.26f, float outerR = 0.45f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;
            float midR = (innerR + outerR) * 0.5f;
            float halfW = (outerR - innerR) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(r - midR) - halfW;
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateThinRingSprite(int size = 160)
        {
            return CreateThickRingSprite(size, 0.415f, 0.465f);
        }

        public static Sprite CreateHollowStarSprite(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            const int numVertices = 10;
            var poly = new Vector2[numVertices];
            float outerR = 0.41f;
            float innerR = 0.19f;

            for (int i = 0; i < numVertices; i++)
            {
                float angle = Mathf.PI * 0.5f + i * (Mathf.PI / 5f);
                float r = (i % 2 == 0) ? outerR : innerR;
                poly[i] = new Vector2(0.5f + Mathf.Cos(angle) * r, 0.5f + Mathf.Sin(angle) * r);
            }

            var pixels = new Color32[size * size];
            float aa = 1.8f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float dist = SignedDistancePolygon(new Vector2(px, py), poly);
                    float d = Mathf.Abs(dist) - 0.042f;
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateTriangleSprite(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var poly = new[]
            {
                new Vector2(0.86f, 0.50f),
                new Vector2(0.20f, 0.86f),
                new Vector2(0.20f, 0.14f)
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float dist = SignedDistancePolygon(new Vector2(px, py), poly);
                    float alpha = Mathf.Clamp01(0.5f - dist / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateCornerTriangleSprite(int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var poly = new[]
            {
                new Vector2(0.0f, 0.0f),
                new Vector2(1.0f, 0.0f),
                new Vector2(0.0f, 1.0f)
            };

            var pixels = new Color32[size * size];
            float aa = 1.5f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float dist = SignedDistancePolygon(new Vector2(px, py), poly);
                    float alpha = Mathf.Clamp01(0.5f - dist / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateCapsuleSprite(int size = 128)
        {
            const int radius = 61;
            return CreateRoundedRectSprite(size, radius);
        }

        public static AudioClip CreatePopSound()
        {
            const int sampleRate = 44100;
            const float duration = 0.12f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            var data = new float[samples];

            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float norm = (float)i / samples;
                float freq = Mathf.Lerp(560f, 1180f, norm);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, norm * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - norm, 1.8f);
                data[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.25f) * env * 0.35f;
            }

            var clip = AudioClip.Create("PopSound", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateFinishSound()
        {
            const int sampleRate = 44100;
            const float duration = 0.45f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            var data = new float[samples];

            float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.50f };
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float norm = (float)i / samples;
                float sum = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    float start = n * 0.06f;
                    if (t >= start)
                    {
                        float localT = t - start;
                        float env = Mathf.Exp(-localT * 6.5f) * Mathf.Min(1f, localT * 60f);
                        sum += Mathf.Sin(2f * Mathf.PI * freqs[n] * localT) * env;
                    }
                }
                data[i] = sum * 0.18f * (1f - norm * 0.4f);
            }

            var clip = AudioClip.Create("FinishSound", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateCritSound()
        {
            const int sampleRate = 44100;
            const float duration = 0.16f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            var data = new float[samples];

            float p1 = 0f;
            float p2 = 0f;
            for (int i = 0; i < samples; i++)
            {
                float norm = (float)i / samples;
                float f1 = Mathf.Lerp(980f, 1760f, Mathf.Min(1f, norm * 2f));
                float f2 = f1 * 1.5f;
                p1 += 2f * Mathf.PI * f1 / sampleRate;
                p2 += 2f * Mathf.PI * f2 / sampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, norm * 10f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - norm, 1.5f);
                data[i] = (Mathf.Sin(p1) * 0.6f + Mathf.Sin(p2) * 0.4f) * env * 0.34f;
            }

            var clip = AudioClip.Create("CritSound", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateComboSound()
        {
            const int sampleRate = 44100;
            const float duration = 0.22f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            var data = new float[samples];

            float[] freqs = { 659.25f, 880.00f, 1174.66f };
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float norm = (float)i / samples;
                float sum = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    float start = n * 0.025f;
                    if (t >= start)
                    {
                        float lt = t - start;
                        float env = Mathf.Exp(-lt * 10f) * Mathf.Min(1f, lt * 90f);
                        sum += Mathf.Sin(2f * Mathf.PI * freqs[n] * lt) * env;
                    }
                }
                data[i] = sum * 0.22f * (1f - norm * 0.25f);
            }

            var clip = AudioClip.Create("ComboSound", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static Sprite CreateCardFrameSprite(int width = 180, int height = 240)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[width * height];
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            float radius = 12f;
            float borderThickness = 3.0f;
            float cornerSize = 24f;

            for (int y = 0; y < height; y++)
            {
                float py = y + 0.5f;
                float ay = Mathf.Abs(py - halfH);
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f;
                    float ax = Mathf.Abs(px - halfW);

                    float qx = Mathf.Max(ax - (halfW - radius), 0f);
                    float qy = Mathf.Max(ay - (halfH - radius), 0f);
                    float outerDist = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - outerDist);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * width + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Top-right and bottom-left white corner triangles
                    float dTR = (width - px) + (height - py);
                    float dBL = px + py;
                    bool inCornerTri = (dTR < cornerSize) || (dBL < cornerSize);
                    bool inBorder = outerDist > -borderThickness;

                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    if (inCornerTri || inBorder)
                    {
                        pixels[y * width + x] = new Color32(255, 255, 255, aByte);
                    }
                    else
                    {
                        pixels[y * width + x] = new Color32(8, 8, 10, aByte);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateFlameSprite(int size = 160)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var outer = new[]
            {
                new Vector2(0.50f, 0.88f),
                new Vector2(0.68f, 0.64f),
                new Vector2(0.76f, 0.70f),
                new Vector2(0.75f, 0.42f),
                new Vector2(0.66f, 0.22f),
                new Vector2(0.50f, 0.16f),
                new Vector2(0.34f, 0.22f),
                new Vector2(0.25f, 0.42f),
                new Vector2(0.24f, 0.70f),
                new Vector2(0.32f, 0.64f)
            };

            var inner = new[]
            {
                new Vector2(0.50f, 0.74f),
                new Vector2(0.62f, 0.50f),
                new Vector2(0.60f, 0.29f),
                new Vector2(0.50f, 0.22f),
                new Vector2(0.40f, 0.29f),
                new Vector2(0.38f, 0.50f)
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    var p = new Vector2(px, py);
                    float dOuter = SignedDistancePolygon(p, outer) - 0.015f;
                    float alpha = Mathf.Clamp01(0.5f - dOuter / aa);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float dInner = SignedDistancePolygon(p, inner) - 0.01f;
                    float innerMix = Mathf.Clamp01(0.5f - dInner / (aa * 1.5f));
                    Color c = Color.Lerp(new Color32(255, 68, 0, 255), new Color32(255, 148, 0, 255), innerMix);
                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(c.r * 255f),
                        (byte)Mathf.RoundToInt(c.g * 255f),
                        (byte)Mathf.RoundToInt(c.b * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f)
                    );
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateWaterDropSprite(int size = 160)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float dx = px - 0.5f;
                    float dy = py - 0.37f;
                    float dCircle = Mathf.Sqrt(dx * dx + dy * dy) - 0.245f;

                    float coneT = Mathf.Clamp01((0.86f - py) / 0.49f);
                    float coneHalfW = coneT * 0.248f;
                    float dCone = (py >= 0.37f && py <= 0.86f) ? (Mathf.Abs(dx) - coneHalfW) : 1f;

                    float d = Mathf.Min(dCircle, dCone);
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateLightningSprite(int size = 160)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var poly = new[]
            {
                new Vector2(0.58f, 0.88f),
                new Vector2(0.28f, 0.48f),
                new Vector2(0.50f, 0.48f),
                new Vector2(0.42f, 0.12f),
                new Vector2(0.72f, 0.52f),
                new Vector2(0.50f, 0.52f)
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float dist = SignedDistancePolygon(new Vector2(px, py), poly);
                    float alpha = Mathf.Clamp01(0.5f - dist / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateSnowflakeSprite(int size = 160)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = 1f;

                    // 6 spokes + arrowhead tips
                    for (int k = 0; k < 6; k++)
                    {
                        float ang = k * Mathf.PI / 3f + Mathf.PI * 0.5f;
                        float ca = Mathf.Cos(ang);
                        float sa = Mathf.Sin(ang);
                        float along = dx * ca + dy * sa;
                        float perp = Mathf.Abs(-dx * sa + dy * ca);

                        float dSpoke = Mathf.Max(perp - 0.024f, Mathf.Max(-along, along - 0.38f));
                        d = Mathf.Min(d, dSpoke);

                        // Tip arrowhead
                        float tipD = along - 0.42f;
                        if (along > 0.25f && along <= 0.43f)
                        {
                            float halfArrow = (0.43f - along) * 0.62f;
                            float dArrow = Mathf.Max(perp - halfArrow, Mathf.Max(0.29f - along, tipD));
                            d = Mathf.Min(d, dArrow);
                        }
                    }

                    // Inner hexagon ring
                    float dHexRing = Mathf.Abs(r - 0.165f) - 0.024f;
                    d = Mathf.Min(d, dHexRing);

                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateGrassSprite(int size = 160)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var poly = new[]
            {
                new Vector2(0.16f, 0.20f),
                new Vector2(0.16f, 0.64f),
                new Vector2(0.35f, 0.36f),
                new Vector2(0.50f, 0.78f),
                new Vector2(0.65f, 0.36f),
                new Vector2(0.84f, 0.64f),
                new Vector2(0.84f, 0.20f)
            };

            var pixels = new Color32[size * size];
            float aa = 1.6f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float dist = SignedDistancePolygon(new Vector2(px, py), poly);
                    float alpha = Mathf.Clamp01(0.5f - dist / aa);
                    byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float SignedDistancePolygon(Vector2 p, Vector2[] v)
        {
            int n = v.Length;
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;

            for (int i = 0, j = n - 1; i < n; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                float proj = Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                Vector2 b = w - e * proj;
                d = Mathf.Min(d, Vector2.Dot(b, b));

                bool c1 = p.y >= v[i].y;
                bool c2 = p.y < v[j].y;
                bool c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                {
                    s *= -1f;
                }
            }

            return s * Mathf.Sqrt(d);
        }
    }
}
