using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TimeMachine.UI
{
    /// <summary>
    /// Рантайм-страховка для Android APK (в т.ч. Samsung Galaxy S20 FE, Android 13 / One UI 5.1):
    /// гарантирует портретную ориентацию 9:16, активную камеру, рабочие материалы, текстуры,
    /// читаемый кириллический шрифт TextMeshPro и не сворачивающийся UI.
    /// </summary>
    public static class RuntimeCloudBootstrapGuard
    {
        private static readonly Color32 PetersburgSkyColor = new Color32(0xB8, 0xCE, 0xE0, 0xFF);
        private static TMP_FontAsset _runtimeCyrillicFont;
        private static Sprite _roundedUiSprite;
        private static Sprite _circleUiSprite;
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(16);
        private static readonly Dictionary<string, Material> ThemedMaterials = new Dictionary<string, Material>(32);

        private struct ThemeRule
        {
            public string texture;
            public float tileX;
            public float tileY;

            public ThemeRule(string texture, float tileX, float tileY)
            {
                this.texture = texture;
                this.tileX = tileX;
                this.tileY = tileY;
            }
        }

        private static readonly Dictionary<string, ThemeRule> ObjectThemeRules = new Dictionary<string, ThemeRule>(StringComparer.Ordinal)
        {
            { "ENV_Quarter_Ground", new ThemeRule("tex_ground_paving", 92f, 92f) },
            { "ENV_Hill_Mound", new ThemeRule("tex_grass", 6f, 4f) },
            { "ENV_Playground_Zone", new ThemeRule("tex_grass", 6f, 6f) },
            { "ENV_DogPark_Zone", new ThemeRule("tex_grass", 7f, 4f) },
            { "ENV_House71_Block", new ThemeRule("tex_facade_silicate", 1f, 1f) },
            { "ENV_House57_Body", new ThemeRule("tex_facade_silicate", 1f, 1f) },
            { "ENV_House53_Body", new ThemeRule("tex_facade_silicate", 1f, 1f) },
            { "ENV_ZimaLeto_Tower1", new ThemeRule("tex_facade_zimaleto", 2f, 6f) },
            { "ENV_ZimaLeto_Tower2", new ThemeRule("tex_facade_zimaleto", 2f, 6f) },
            { "ENV_ZimaLeto_Entrance9_6", new ThemeRule("tex_facade_zimaleto", 1f, 1f) },
            { "ENV_Factory17_LitP", new ThemeRule("tex_facade_factory", 1f, 1f) },
            { "ENV_Bridge_SteelTruss", new ThemeRule("tex_steel_bridge", 8f, 2f) },
            { "ENV_Bridge_AbutmentWest", new ThemeRule("tex_concrete_grey", 2f, 1.5f) },
            { "ENV_Bridge_Footbridge", new ThemeRule("tex_concrete_grey", 10f, 1f) },
            { "ENV_RailwaySpur_Abandoned", new ThemeRule("tex_concrete_grey", 12f, 1f) }
        };

        private static readonly Dictionary<string, ThemeRule> MaterialThemeRules = new Dictionary<string, ThemeRule>(StringComparer.Ordinal)
        {
            { "Mat_Ground_Beige", new ThemeRule("tex_ground_paving", 30f, 30f) },
            { "Mat_Grass_Olive", new ThemeRule("tex_grass", 5f, 5f) },
            { "Mat_Brick_Terracotta", new ThemeRule("tex_brick_terracotta", 3f, 3f) },
            { "Mat_Concrete_Grey", new ThemeRule("tex_concrete_grey", 3f, 3f) },
            { "Mat_Silicate_LightGrey", new ThemeRule("tex_silicate_lightgrey", 3f, 3f) },
            { "Mat_Bridge_Steel", new ThemeRule("tex_steel_bridge", 5f, 2f) },
            { "Mat_Kitchen_Ochre", new ThemeRule("tex_kitchen_ochre", 3f, 3f) },
            { "Mat_ZimaLeto_LimeBlue", new ThemeRule("tex_zimaleto_limeblue", 1.5f, 1.5f) },
            { "Mat_Player_Sonya", new ThemeRule("tex_player_sonya", 2f, 2f) },
            { "Mat_Companion_Sasha", new ThemeRule("tex_companion_sasha", 2f, 2f) },
            { "Mat_Accent_Red", new ThemeRule("tex_accent_red", 2f, 2f) },
            { "Mat_Fallback_Beige", new ThemeRule("tex_silicate_lightgrey", 2f, 2f) }
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsurePlayableRuntimeState()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Application.targetFrameRate = 60;

            EnsureCameraAndLight();
            RepairBrokenMaterials();
            ApplyTextureTheme();
            EnsureCyrillicTmpFonts();
            ApplyUiTheme();
            SafeAreaFitter.ReapplyAll();
            EnsureUiCanvasHealthy();
            EnsureFallbackDiagnosticIfSceneEmpty();
        }

        private static void EnsureCameraAndLight()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            }

            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.transform.position = new Vector3(0f, 3.5f, -12.7f);
                camGo.transform.LookAt(new Vector3(0f, 1.5f, -5.0f));
            }

            if (RenderSettings.skybox == null || cam.clearFlags == CameraClearFlags.Skybox)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = PetersburgSkyColor;
            }

            if (UnityEngine.Object.FindAnyObjectByType<Light>() == null)
            {
                GameObject lightGo = new GameObject("Runtime_Directional_Light");
                Light dirLight = lightGo.AddComponent<Light>();
                dirLight.type = LightType.Directional;
                dirLight.color = new Color32(0xE3, 0xE8, 0xF0, 0xFF);
                dirLight.intensity = 1.15f;
                lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            }
        }

        private static void RepairBrokenMaterials()
        {
            bool isSrp = GraphicsSettings.defaultRenderPipeline != null || QualitySettings.renderPipeline != null;
            Shader safeShader = isSrp
                ? (Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                    ?? Shader.Find("Sprites/Default"))
                : (Shader.Find("Standard")
                    ?? Shader.Find("Mobile/Diffuse")
                    ?? Shader.Find("Legacy Shaders/Diffuse")
                    ?? Shader.Find("Sprites/Default"));

            if (safeShader == null)
            {
                return;
            }

            MeshRenderer[] renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(
                FindObjectsInactive.Include);

            Material defaultFallback = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;

                Material current = mr.sharedMaterial;
                bool needsRepair = current == null
                    || current.shader == null
                    || string.Equals(current.shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal)
                    || (!isSrp && current.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
                    || (isSrp && string.Equals(current.shader.name, "Standard", StringComparison.Ordinal));

                if (!needsRepair)
                {
                    continue;
                }

                if (current != null)
                {
                    Color preservedColor = new Color32(0xC8, 0xC2, 0xB8, 0xFF);
                    if (current.HasProperty("_BaseColor")) preservedColor = current.GetColor("_BaseColor");
                    else if (current.HasProperty("_Color")) preservedColor = current.GetColor("_Color");

                    Material repaired = new Material(safeShader);
                    repaired.name = current.name;
                    repaired.color = preservedColor;
                    if (repaired.HasProperty("_BaseColor")) repaired.SetColor("_BaseColor", preservedColor);
                    if (repaired.HasProperty("_Smoothness")) repaired.SetFloat("_Smoothness", 0f);
                    if (repaired.HasProperty("_Glossiness")) repaired.SetFloat("_Glossiness", 0f);
                    mr.sharedMaterial = repaired;
                }
                else
                {
                    if (defaultFallback == null)
                    {
                        defaultFallback = new Material(safeShader);
                        defaultFallback.name = "Mat_Fallback_Beige";
                        defaultFallback.color = new Color32(0xC8, 0xC2, 0xB8, 0xFF);
                    }
                    mr.sharedMaterial = defaultFallback;
                }
            }
        }

        private static void ApplyTextureTheme()
        {
            MeshRenderer[] renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(
                FindObjectsInactive.Include);

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;

                Material source = mr.sharedMaterial;
                if (source == null) continue;

                ThemeRule rule;
                bool hasRule = ObjectThemeRules.TryGetValue(mr.gameObject.name, out rule);
                if (!hasRule)
                {
                    hasRule = MaterialThemeRules.TryGetValue(source.name, out rule);
                }
                if (!hasRule)
                {
                    continue;
                }

                Texture2D texture = LoadThemeTexture(rule.texture);
                if (texture == null)
                {
                    continue;
                }

                mr.sharedMaterial = GetThemedMaterial(source, texture, new Vector2(rule.tileX, rule.tileY));
            }
        }

        private static Texture2D LoadThemeTexture(string textureName)
        {
            if (string.IsNullOrEmpty(textureName))
            {
                return null;
            }

            Texture2D cached;
            if (TextureCache.TryGetValue(textureName, out cached) && cached != null)
            {
                return cached;
            }

            Texture2D loaded = Resources.Load<Texture2D>("Art/Textures/" + textureName);
            if (loaded != null)
            {
                TextureCache[textureName] = loaded;
            }
            return loaded;
        }

        private static Material GetThemedMaterial(Material source, Texture2D texture, Vector2 tiling)
        {
            string key = source.name + "|" + texture.name + "|" + tiling.x.ToString("0.##") + "x" + tiling.y.ToString("0.##");
            Material cached;
            if (ThemedMaterials.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            Material themed = new Material(source);
            themed.name = source.name + "_Themed";
            if (themed.HasProperty("_MainTex"))
            {
                themed.SetTexture("_MainTex", texture);
                themed.SetTextureScale("_MainTex", tiling);
            }
            if (themed.HasProperty("_BaseMap"))
            {
                themed.SetTexture("_BaseMap", texture);
                themed.SetTextureScale("_BaseMap", tiling);
            }
            if (themed.HasProperty("_Metallic")) themed.SetFloat("_Metallic", 0f);
            if (themed.HasProperty("_Glossiness")) themed.SetFloat("_Glossiness", 0.08f);
            if (themed.HasProperty("_Smoothness")) themed.SetFloat("_Smoothness", 0.08f);
            themed.enableInstancing = false;

            ThemedMaterials[key] = themed;
            return themed;
        }

        private static void ApplyUiTheme()
        {
            _roundedUiSprite = _roundedUiSprite != null ? _roundedUiSprite : CreateRoundedRectSprite(64, 15f, 22);
            _circleUiSprite = _circleUiSprite != null ? _circleUiSprite : CreateCircleSprite(64);

            Image[] images = UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Include);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null) continue;

                string n = img.name;
                if (n == "WatercolorTransitionOverlay" || n == "CompassNeedle")
                {
                    continue;
                }

                if (n == "JoystickBase" || n == "JoystickHandle" || n == "CompassWidget")
                {
                    if (_circleUiSprite != null)
                    {
                        img.sprite = _circleUiSprite;
                        img.type = Image.Type.Simple;
                        img.pixelsPerUnitMultiplier = 1f;
                    }
                }
                else if (_roundedUiSprite != null)
                {
                    img.sprite = _roundedUiSprite;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                }
            }

            Canvas.ForceUpdateCanvases();
        }

        private static Sprite CreateRoundedRectSprite(int size, float radius, int border)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "OkhtaUI_RoundedRect";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float innerHalf = half - radius;
            for (int y = 0; y < size; y++)
            {
                float py = Mathf.Abs(y + 0.5f - half);
                float dy = Mathf.Max(py - innerHalf, 0f);
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - half);
                    float dx = Mathf.Max(px - innerHalf, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float coverage = Mathf.Clamp01(radius - dist + 0.5f);
                    float inside = Mathf.Clamp01(radius - dist);
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(226f, 255f, Mathf.Clamp01(inside / 3f)));
                    pixels[y * size + x] = new Color32(shade, shade, shade, (byte)Mathf.RoundToInt(coverage * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "OkhtaUI_Circle";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float radius = half - 1f;
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float coverage = Mathf.Clamp01(radius - dist + 0.5f);
                    float inside = Mathf.Clamp01(radius - dist);
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(226f, 255f, Mathf.Clamp01(inside / 3f)));
                    pixels[y * size + x] = new Color32(shade, shade, shade, (byte)Mathf.RoundToInt(coverage * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static void EnsureUiCanvasHealthy()
        {
            Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                if (!canvas.enabled)
                {
                    canvas.enabled = true;
                }
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.worldCamera = null;
                }
                canvas.additionalShaderChannels |=
                    AdditionalCanvasShaderChannels.TexCoord1 |
                    AdditionalCanvasShaderChannels.Normal |
                    AdditionalCanvasShaderChannels.Tangent;
            }

            GameObject safeRoot = GameObject.Find("SafeAreaRoot");
            if (safeRoot != null)
            {
                RectTransform rt = safeRoot.GetComponent<RectTransform>();
                if (rt != null && ((rt.anchorMax.x - rt.anchorMin.x) < 0.5f || (rt.anchorMax.y - rt.anchorMin.y) < 0.5f))
                {
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }
        }

        private static void EnsureCyrillicTmpFonts()
        {
            TMP_FontAsset bundledFont = Resources.Load<TMP_FontAsset>("Fonts/Okhta_Runtime_SDF");
            TMP_FontAsset bundledFallback = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF - Fallback");

            TMP_FontAsset cyrillicFont = bundledFont != null ? bundledFont : bundledFallback;
            if (cyrillicFont == null)
            {
                cyrillicFont = GetOrCreateRuntimeCyrillicFont();
            }

            if (bundledFont != null && bundledFallback != null && bundledFont != bundledFallback)
            {
                AttachFallback(bundledFont, bundledFallback);
            }

            TMP_FontAsset primaryFont = bundledFont != null ? bundledFont : cyrillicFont;
            if (primaryFont == null)
            {
                return;
            }

            TMP_Text[] allTexts = UnityEngine.Object.FindObjectsByType<TMP_Text>(
                FindObjectsInactive.Include);

            HashSet<TMP_FontAsset> patchedFonts = new HashSet<TMP_FontAsset>();
            for (int i = 0; i < allTexts.Length; i++)
            {
                TMP_Text tmp = allTexts[i];
                if (tmp == null) continue;

                if (tmp.text == "\u2715")
                {
                    tmp.text = "\u00D7";
                }

                if (tmp.font == null)
                {
                    tmp.font = primaryFont;
                }
                else if (cyrillicFont != null && tmp.font != cyrillicFont && patchedFonts.Add(tmp.font))
                {
                    AttachFallback(tmp.font, cyrillicFont);
                }

                tmp.ForceMeshUpdate();
            }
        }

        private static void AttachFallback(TMP_FontAsset target, TMP_FontAsset fallback)
        {
            if (target == null || fallback == null || target == fallback)
            {
                return;
            }

            if (target.fallbackFontAssetTable == null)
            {
                target.fallbackFontAssetTable = new List<TMP_FontAsset>();
            }

            if (!target.fallbackFontAssetTable.Contains(fallback))
            {
                target.fallbackFontAssetTable.Insert(0, fallback);
            }
        }

        private static TMP_FontAsset GetOrCreateRuntimeCyrillicFont()
        {
            if (_runtimeCyrillicFont != null)
            {
                return _runtimeCyrillicFont;
            }

            try
            {
                Font osFont = null;
                try
                {
                    osFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Roboto", "Noto Sans", "Droid Sans", "Arial", "sans-serif" },
                        36);
                }
                catch
                {
                    osFont = null;
                }

                if (osFont == null)
                {
                    osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }

                if (osFont == null)
                {
                    return null;
                }

                _runtimeCyrillicFont = TMP_FontAsset.CreateFontAsset(osFont);
                if (_runtimeCyrillicFont != null)
                {
                    UnityEngine.Object.DontDestroyOnLoad(_runtimeCyrillicFont);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RuntimeGuard] Ошибка создания кириллического TMP_FontAsset: {ex.Message}");
            }

            return _runtimeCyrillicFont;
        }

        private static void EnsureFallbackDiagnosticIfSceneEmpty()
        {
            bool hasManagers = GameObject.Find("--- MANAGERS ---") != null;
            Canvas existingCanvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            if (hasManagers && existingCanvas != null)
            {
                return;
            }

            GameObject canvasGo = new GameObject("Canvas_RuntimeDiagnostic");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2400f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject panelGo = new GameObject("DiagnosticPanel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            Image bg = panelGo.AddComponent<Image>();
            bg.color = new Color32(0xF7, 0xF1, 0xE3, 0xEE);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.08f, 0.30f);
            panelRt.anchorMax = new Vector2(0.92f, 0.70f);
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;

            GameObject textGo = new GameObject("DiagnosticText");
            textGo.transform.SetParent(panelGo.transform, false);
            Text uiText = textGo.AddComponent<Text>();
            uiText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            uiText.fontSize = 34;
            uiText.color = new Color32(0x2B, 0x2B, 0x2B, 0xFF);
            uiText.alignment = TextAnchor.MiddleCenter;

            Scene active = SceneManager.GetActiveScene();
            bool srpActive = GraphicsSettings.defaultRenderPipeline != null || QualitySettings.renderPipeline != null;
            uiText.text =
                "Машина времени: диагностика запуска\n\n" +
                $"Сцена: {active.name} (объектов: {active.rootCount})\n" +
                $"Managers: {hasManagers} | Canvas: {existingCanvas != null}\n" +
                $"API: {SystemInfo.graphicsDeviceType} | SRP: {srpActive}\n" +
                $"GPU: {SystemInfo.graphicsDeviceName}\n\n" +
                "Проверьте строку [CloudBuild] в логе cloud.unity.com.";

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = new Vector2(0.05f, 0.05f);
            textRt.anchorMax = new Vector2(0.95f, 0.95f);
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
        }
    }
}
