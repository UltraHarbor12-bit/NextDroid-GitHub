using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NextDroid
{
    /// <summary>
    /// Universal Runtime Shader Transformer for Digimon World: Next Order (PS Vita -> Android ARM64).
    /// Resolves AssetBundles, Prefabs, UGUI Graphics, 3D Renderers, Terrains, Field Splatmap Grounds,
    /// ParticleSystems, Projectors, UI Depth Cutout masks, Digimon _EyeTex overlays (TEXCOORD1),
    /// Skyboxes, and Unity 5.2 legacy bitmap Font spacing into Adreno 618 FP16 assets.
    /// </summary>
    public static class NextDroidShaderResolver
    {
        private static Shader s_UniversalUI;
        private static Shader s_UniversalUIAdditive;
        private static Shader s_UniversalUIDepthCutout;
        private static Shader s_UniversalToon3D;
        private static Shader s_UniversalCutout3D;
        private static Shader s_UniversalTransparent3D;
        private static Shader s_UniversalSkybox;
        private static Shader s_UniversalTerrain;
        private static Shader s_UniversalFieldGround;
        private static Shader s_UniversalProjector;
        private static Shader s_UniversalProjectorAlpha;
        private static Shader s_UniversalSprite3D;
        private static Shader s_UniversalSpriteAdditive;
        private static Shader s_UniversalEvo3D;
        private static Shader s_UniversalHologram;
        private static Material s_SpriteAlphaMat;
        private static Material s_SpriteAddMat;
        private static bool s_Initialized;

        private static readonly HashSet<int> s_ResolvedMaterialIds = new HashSet<int>();
        private static readonly HashSet<int> s_ResolvedTerrainIds = new HashSet<int>();
        private static readonly HashSet<int> s_FixedFontIds = new HashSet<int>();
        private static readonly HashSet<string> s_LoggedShaders = new HashSet<string>();

        public static void Initialize()
        {
            if (s_Initialized) return;
            s_Initialized = true;

            s_UniversalUI = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalUI");
            s_UniversalUIAdditive = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalUIAdditive");
            s_UniversalUIDepthCutout = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalUIDepthCutout");
            s_UniversalToon3D = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalToon3D");
            s_UniversalCutout3D = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalCutout3D");
            s_UniversalTransparent3D = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalTransparent3D");
            s_UniversalSkybox = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalSkybox");
            s_UniversalTerrain = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalTerrain");
            s_UniversalFieldGround = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalFieldGround");
            s_UniversalProjector = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalProjector");
            s_UniversalProjectorAlpha = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalProjectorAlpha");
            s_UniversalSprite3D = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalSprite3D");
            s_UniversalSpriteAdditive = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalSpriteAdditive");
            s_UniversalEvo3D = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalEvo3D");
            s_UniversalHologram = Resources.Load<Shader>("NextDroidShaders/NextDroid_UniversalHologram");
            EnsureSpriteMaterials();

            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;

            Debug.Log(string.Format(
                "[NextDroidShader] Initialized: UI={0} UIAdd={1} UIDepth={2} Toon3D={3} Cutout3D={4} Trans3D={5} Sky={6} Terrain={7} FieldGround={8} Proj={9} Spr3D={10} SprAdd={11}",
                s_UniversalUI != null,
                s_UniversalUIAdditive != null,
                s_UniversalUIDepthCutout != null,
                s_UniversalToon3D != null,
                s_UniversalCutout3D != null,
                s_UniversalTransparent3D != null,
                s_UniversalSkybox != null,
                s_UniversalTerrain != null,
                s_UniversalFieldGround != null,
                s_UniversalProjector != null,
                s_UniversalSprite3D != null,
                s_UniversalSpriteAdditive != null));
        }

        public static Shader GetEvoShader()
        {
            Initialize();
            return s_UniversalEvo3D ?? s_UniversalToon3D;
        }

        public static Shader GetHologramShader()
        {
            Initialize();
            return s_UniversalHologram ?? s_UniversalTransparent3D;
        }

        public static Shader GetToon3DShader()
        {
            Initialize();
            return s_UniversalToon3D;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SweepActiveScene();
        }

        private static bool IsAlreadyUniversal(Shader sh)
        {
            if (sh == null) return false;
            string n = sh.name;
            return n.StartsWith("NextDroid/") || n.StartsWith("CriMana/");
        }

        private static bool IsKnownDummyOrBroken(Shader sh, bool isUIContext)
        {
            if (sh == null) return true;
            string n = sh.name;
            // NEVER replace Unity internal engine shaders (e.g. Hidden/VideoDecodeAndroid, Hidden/BlitCopy)
            if (!string.IsNullOrEmpty(n) && n.StartsWith("Hidden/") && n != "Hidden/InternalErrorShader")
            {
                return false;
            }
            if (!sh.isSupported) return true;
            if (string.IsNullOrEmpty(n)) return true;
            if (n == "Hidden/InternalErrorShader") return true;
            if (n.StartsWith("Unlit/Transparent Colored")) return true;
            if (n.StartsWith("Unlit/Premultiplied Colored")) return true;
            if (n.StartsWith("Unlit/Additive Colored")) return true;
            if (n == "Unlit/Text" || n.StartsWith("Unlit/Text ")) return true;
            if (n.StartsWith("Unlit/Dynamic Font")) return true;
            if (n.StartsWith("Unlit/Masked Colored")) return true;
            if (n.StartsWith("Unlit/Depth Cutout")) return true;

            // Unity 5.2 PS Vita scene bundles reference Standard / Mobile/Diffuse / Legacy lightmapped shaders
            // whose baked Enlighten lightmaps (Lightmap-0_comp_light) render pitch-black under Unity 2022.
            // IMPORTANT: Leave Legacy Shaders/Particles/* (Additive, Multiply, Alpha Blended) & Transparent/*
            // on Unity's native shaders so AR signs, glows, ripples, and particles stay 100% authentic!
            if (!isUIContext)
            {
                if (n == "Standard" || n.StartsWith("Standard (")) return true;
                if (n == "Mobile/Diffuse" || n.StartsWith("Mobile/Bumped") || n == "Mobile/VertexLit") return true;
                if (n == "Legacy Shaders/Diffuse" || n.StartsWith("Legacy Shaders/Bumped") ||
                    n.StartsWith("Legacy Shaders/Lightmapped/") || n.StartsWith("Legacy Shaders/Self-Illumin/") ||
                    n.StartsWith("Legacy Shaders/Reflective/"))
                {
                    return true;
                }
                if (n.StartsWith("BB_")) return true;
                if (n.StartsWith("Nature/Terrain")) return true;
            }
            return false;
        }

        private static bool IsCharacterModel(string matLower, string ownerLower)
        {
            // Digimon models (a001_c00, b006_c00, f003_c00, g001_c00), eggs (egg01..egg12),
            // and humans (z003_*, z004_*, face_*) always use opaque UniversalToon3D (DXT5 alpha is gloss, not cutout).
            if (matLower.StartsWith("egg") || ownerLower.StartsWith("egg")) return true;
            if (ownerLower.Contains("grp_mesh")) return true;
            if (matLower.StartsWith("z00") || matLower.StartsWith("face_")) return true;
            if (matLower.Length >= 8 && matLower[4] == '_' && matLower[5] == 'c' &&
                matLower[0] >= 'a' && matLower[0] <= 'z' &&
                matLower[1] >= '0' && matLower[1] <= '9')
            {
                return true;
            }
            return false;
        }

        private static bool IsOpaqueWorldModel(string matLower, string ownerLower)
        {
            if (matLower.Contains("_glow") || matLower.Contains("_grow") || ownerLower.Contains("_glow")) return false;
            if (matLower.Contains("_background_") || matLower.Contains("_obj_")) return true;
            return false;
        }

        public static void ResolveSkyboxMaterial(Material skyMat, string ownerHint = "RenderSettings.skybox")
        {
            if (skyMat == null) return;
            Initialize();

            int id = skyMat.GetInstanceID();
            if (s_ResolvedMaterialIds.Contains(id)) return;

            Shader orig = skyMat.shader;
            if (IsAlreadyUniversal(orig) || !IsKnownDummyOrBroken(orig, false))
            {
                s_ResolvedMaterialIds.Add(id);
                return;
            }

            string origName = orig != null ? orig.name : "<null>";
            if (s_UniversalSkybox != null)
            {
                skyMat.shader = s_UniversalSkybox;
                if (s_LoggedShaders.Add("SKY|" + origName + "|" + skyMat.name))
                {
                    Debug.Log(string.Format(
                        "[NextDroidShader] Skybox '{0}' mat='{1}' owner='{2}' -> 'NextDroid/UniversalSkybox'",
                        origName, skyMat.name, ownerHint));
                }
            }
            s_ResolvedMaterialIds.Add(id);
        }

        public static void ResolveTerrain(Terrain terrain)
        {
            if (terrain == null || s_UniversalTerrain == null) return;
            int id = terrain.GetInstanceID();
            if (s_ResolvedTerrainIds.Contains(id)) return;

            Material cur = terrain.materialTemplate;
            if (cur == null || cur.shader == null || !cur.shader.isSupported || !cur.shader.name.StartsWith("NextDroid/"))
            {
                Material tMat = new Material(s_UniversalTerrain);
                tMat.name = "NextDroidTerrain_" + terrain.name;
                terrain.materialTemplate = tMat;
                s_ResolvedMaterialIds.Add(tMat.GetInstanceID());
                Debug.Log("[NextDroidShader] Assigned UniversalTerrain splatmap shader to Terrain '" + terrain.name + "'");
            }
            s_ResolvedTerrainIds.Add(id);
        }

        public static void ResolveMaterial(Material mat, bool isUIContext = false, string ownerHint = "", bool isParticle = false)
        {
            if (mat == null) return;
            Initialize();

            int id = mat.GetInstanceID();
            if (s_ResolvedMaterialIds.Contains(id)) return;

            Shader orig = mat.shader;
            if (IsAlreadyUniversal(orig))
            {
                s_ResolvedMaterialIds.Add(id);
                return;
            }

            if (!IsKnownDummyOrBroken(orig, isUIContext))
            {
                s_ResolvedMaterialIds.Add(id);
                return;
            }

            string origName = orig != null ? orig.name : "<null>";
            string matName = mat.name ?? "";
            string matLower = matName.ToLowerInvariant();
            string ownerLower = (ownerHint ?? "").ToLowerInvariant();
            string lower = origName.ToLowerInvariant();
            string metaLower = matLower + " " + ownerLower;
            int savedQueue = mat.renderQueue;

            // Detect skybox/skydome materials (e.g. sky9901, sky0201_0, sky0201_1, sky0201_2)
            if (lower.Contains("sky") || matLower.StartsWith("sky") || metaLower.Contains("skybox") || metaLower.Contains("skydome"))
            {
                ResolveSkyboxMaterial(mat, ownerHint);
                return;
            }

            bool isChar = IsCharacterModel(matLower, ownerLower);
            bool isOpaqueWorld = IsOpaqueWorldModel(matLower, ownerLower);
            Shader target = PickUniversalShader(lower, matLower, metaLower, isUIContext, isParticle, isChar, isOpaqueWorld, savedQueue);
            if (target == null)
            {
                target = s_UniversalUI ?? s_UniversalToon3D;
            }

            if (target != null)
            {
                // Swap shader FIRST so Unity binds all serialized Material SavedProperties!
                mat.shader = target;

                // Auto-detect BB_SF/BG/BB_SF_MAP_Shader (_Channel_Map + _Base_Map + _Map_R/G/B + _Light_map)
                // even when the PS Vita shader name was stripped!
                if (target == s_UniversalToon3D && s_UniversalFieldGround != null && !isUIContext && !isParticle)
                {
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    if (mainTex == null)
                    {
                        mat.shader = s_UniversalFieldGround;
                        Texture chMap = mat.GetTexture("_Channel_Map");
                        Texture baseMap = mat.GetTexture("_Base_Map");
                        if (chMap != null || baseMap != null)
                        {
                            target = s_UniversalFieldGround;
                        }
                        else
                        {
                            mat.shader = s_UniversalToon3D;
                        }
                    }
                }

                // Check _EyeTex AFTER shader swap (BB_Toon/Lighted Env Rim Digimon always uses TEXCOORD1)
                bool hasEyeTex = false;
                string eyeTexName = "";
                if (mat.HasProperty("_EyeTex"))
                {
                    Texture eyeTex = mat.GetTexture("_EyeTex");
                    if (eyeTex != null)
                    {
                        hasEyeTex = true;
                        eyeTexName = eyeTex.name;
                        eyeTex.wrapMode = TextureWrapMode.Clamp;
                    }
                }
                if (mat.HasProperty("_UseEyeTex"))
                {
                    mat.SetFloat("_UseEyeTex", hasEyeTex ? 1.0f : 0.0f);
                }

                // Preserve renderQueue ONLY for non-character/non-ground materials
                if (!isChar && target != s_UniversalFieldGround && savedQueue > 0 && savedQueue != 2000)
                {
                    mat.renderQueue = savedQueue;
                }

                string logKey = origName + "|" + matName + "|" + (isUIContext ? "UI" : "3D");
                if (s_LoggedShaders.Add(logKey))
                {
                    string texHint = "";
                    if (target == s_UniversalFieldGround)
                    {
                        Texture bm = mat.GetTexture("_Base_Map");
                        Texture cm = mat.GetTexture("_Channel_Map");
                        texHint = string.Format(" field(base={0},ch={1})", bm != null ? bm.name : "null", cm != null ? cm.name : "null");
                    }
                    else if (matLower.Contains("map_01") || ownerLower.Contains("ground"))
                    {
                        Texture mt = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                        texHint = string.Format(" mainTex={0}", mt != null ? mt.name : "null");
                    }

                    Debug.Log(string.Format(
                        "[NextDroidShader] '{0}' mat='{1}' eye={2}({3}){4} owner='{5}' ({6}, q={7}) -> '{8}'",
                        origName, matName, hasEyeTex, eyeTexName, texHint, ownerHint,
                        isUIContext ? "UI" : (isParticle ? "PTCL" : "3D"), savedQueue, target.name));
                }
            }

            s_ResolvedMaterialIds.Add(id);
        }

        private static Shader PickUniversalShader(
            string lower, string matLower, string metaLower, bool isUIContext, bool isParticle, bool isChar, bool isOpaqueWorld, int queue)
        {
            // 0. Depth-only UI Cutout Masks (used by ExE/portrait masks)
            if (lower.Contains("depth cutout") || metaLower.Contains("depth cutout") || metaLower.Contains("maskimage"))
            {
                return s_UniversalUIDepthCutout;
            }

            // 0b. Unity Projectors (ShadowProjector -> Multiply, BattleArea / battle ring projectors -> Alpha)
            if (!isUIContext && (lower.Contains("projector") || matLower.Contains("projector") ||
                metaLower.Contains("shadowprojector") || matLower.Contains("battlearea") ||
                matLower.Contains("area_shield") || matLower.Contains("_abp")))
            {
                if ((lower.Contains("multiply") || matLower.Contains("shadow") || metaLower.Contains("shadow")) && s_UniversalProjector != null)
                {
                    return s_UniversalProjector;
                }
                if (s_UniversalProjectorAlpha != null)
                {
                    return s_UniversalProjectorAlpha;
                }
            }

            // 0c. Explicit Field Splatmap Ground Shader (BB_SF/BG/BB_SF_MAP_Shader)
            if (!isUIContext && !isParticle && s_UniversalFieldGround != null &&
                (lower.Contains("bb_sf_map") || lower.Contains("map_shader")))
            {
                return s_UniversalFieldGround;
            }

            // 1. Opaque 3D Digimon / Humans / Eggs ALWAYS use UniversalToon3D
            // (prevents invisible Digimon during ExE and invisible Digieggs!)
            if (isChar && !isParticle && !isUIContext)
            {
                return s_UniversalToon3D;
            }

            // 1b. AlphaTest Cutout 3D world props (BB_Mobile/Diffuse at q=2450: trees, grass, waterfalls, fences)
            if (!isUIContext && !isParticle && queue >= 2400 && queue <= 2500)
            {
                return s_UniversalCutout3D;
            }

            // 1c. Opaque world buildings / backgrounds
            if (isOpaqueWorld && !isParticle && !isUIContext)
            {
                return s_UniversalToon3D;
            }

            // 2. Explicit additive (glows, beams, fire, UI highlight bar)
            if (lower.Contains("additive") || lower.Contains("add_") || lower.Contains("/add") ||
                lower.Contains("glow") || lower.Contains("flare") ||
                matLower.EndsWith("_add") || matLower.Contains("_add ") || matLower.Contains("additive") ||
                metaLower.Contains("glow") || metaLower.Contains("flare") ||
                (isUIContext && string.IsNullOrEmpty(lower) && (metaLower.Contains("eff") || metaLower.Contains("light") || metaLower.Contains("cur") || metaLower.Contains("sel"))))
            {
                return s_UniversalUIAdditive;
            }

            // 3. UI / NGUI / Sprites / Fonts / 2D HUD (strict check so "Unlit/Texture" is NOT treated as UI text!)
            bool isUiTextShader = (lower == "unlit/text" || lower.StartsWith("unlit/text "));
            if (isUIContext || isUiTextShader ||
                lower.Contains("ui/") || lower.Contains("gui/") ||
                lower.Contains("sprite") || lower.Contains("font") ||
                lower.Contains("unlit/transparent") ||
                lower.Contains("unlit/premultiplied") || lower.Contains("unlit/masked") ||
                matLower.Contains("bmpfot-") ||
                lower.Contains("2d") || lower.Contains("hud") || lower.Contains("fade"))
            {
                return s_UniversalUI;
            }

            // 4. Particle Systems, Projectors, Battle Rings, Shields, Shadows, ExE FX
            // Note: match "_ba" only as a suffix ("_ba", "_ba ") so "_background_" is NOT matched!
            bool isBlendAlphaSuffix = matLower.EndsWith("_ba") || matLower.Contains("_ba ") || matLower.Contains("_ba(");
            if (isParticle || isBlendAlphaSuffix ||
                lower.Contains("particle") || metaLower.Contains("particle") || metaLower.Contains("ptcl") ||
                metaLower.Contains("projector") || metaLower.Contains("shadow") ||
                metaLower.Contains("battlearea") || metaLower.Contains("area_shield") ||
                metaLower.Contains("target_marker") || matLower.Contains("_abp") ||
                matLower.EndsWith("_sub") || matLower.Contains("_sub ") ||
                matLower.Contains("exe_") || matLower.Contains("uzu") ||
                metaLower.Contains("ring") || metaLower.Contains("aura") ||
                matLower.StartsWith("ef_"))
            {
                return s_UniversalTransparent3D;
            }

            // 5. Cutout / AlphaTest 3D (foliage, grass, hair, fences)
            if (lower.Contains("cutout") || lower.Contains("alphatest") ||
                lower.Contains("alpha_test") || lower.Contains("leaf") || lower.Contains("grass") ||
                matLower.Contains("tree") || matLower.Contains("leaf") || matLower.Contains("grass"))
            {
                return s_UniversalCutout3D;
            }

            // 6. Transparent 3D / Water / Clouds / Effects
            if (lower.Contains("effect") || lower.Contains("fx") ||
                lower.Contains("transparent") || lower.Contains("alpha") || lower.Contains("blend") ||
                lower.Contains("water") || lower.Contains("cloud") ||
                lower.Contains("hologram") || queue >= 2900)
            {
                return s_UniversalTransparent3D;
            }

            // 7. Default 3D world geometry
            return s_UniversalToon3D;
        }

        private static void FixBitmapFonts()
        {
            Font[] fonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < fonts.Length; i++)
            {
                Font f = fonts[i];
                if (f == null || f.dynamic) continue;
                int fid = f.GetInstanceID();
                if (s_FixedFontIds.Contains(fid)) continue;
                s_FixedFontIds.Add(fid);

                CharacterInfo[] infos = f.characterInfo;
                if (infos == null || infos.Length == 0) continue;

                bool changed = false;
                for (int j = 0; j < infos.Length; j++)
                {
                    CharacterInfo ci = infos[j];
                    int gw = Mathf.Max(Mathf.Abs(ci.glyphWidth), Mathf.Abs(ci.maxX - ci.minX));
                    if (gw > 0 && ci.advance < gw)
                    {
                        ci.advance = gw;
                        infos[j] = ci;
                        changed = true;
                    }
                }
                if (changed)
                {
                    f.characterInfo = infos;
                    Debug.Log("[NextDroidShader] Fixed Unity 5.2 bitmap Font advance spacing: '" + f.name + "' (" + infos.Length + " glyphs)");
                }
            }
        }

        public static void ResolveAssetBundle(AssetBundle bundle)
        {
            if (bundle == null || bundle.isStreamedSceneAssetBundle) return;
            Initialize();

            try
            {
                GameObject[] prefabs = bundle.LoadAllAssets<GameObject>();
                for (int i = 0; i < prefabs.Length; i++)
                {
                    ResolveGameObject(prefabs[i]);
                }

                Material[] mats = bundle.LoadAllAssets<Material>();
                for (int i = 0; i < mats.Length; i++)
                {
                    ResolveMaterial(mats[i], false, bundle.name, false);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[NextDroidShader] ResolveAssetBundle warning: " + ex.Message);
            }
        }

        private static void EnsureSpriteMaterials()
        {
            if (s_SpriteAlphaMat == null && s_UniversalSprite3D != null)
            {
                s_SpriteAlphaMat = new Material(s_UniversalSprite3D);
                s_SpriteAlphaMat.name = "NextDroid_Sprite3D_Alpha";
                s_SpriteAlphaMat.color = Color.white;
                s_SpriteAlphaMat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                s_ResolvedMaterialIds.Add(s_SpriteAlphaMat.GetInstanceID());
            }
            if (s_SpriteAddMat == null && s_UniversalSpriteAdditive != null)
            {
                s_SpriteAddMat = new Material(s_UniversalSpriteAdditive);
                s_SpriteAddMat.name = "NextDroid_Sprite3D_Additive";
                s_SpriteAddMat.color = Color.white;
                s_SpriteAddMat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                s_ResolvedMaterialIds.Add(s_SpriteAddMat.GetInstanceID());
            }
        }

        public static void ResolveSpriteRenderer(SpriteRenderer sr)
        {
            if (sr == null) return;
            Initialize();
            EnsureSpriteMaterials();
            if (s_SpriteAlphaMat == null) return;

            Material m = sr.sharedMaterial;
            if (m == s_SpriteAlphaMat || m == s_SpriteAddMat) return;

            string matName = (m != null && m.name != null) ? m.name : "<null>";
            string oldSh = (m != null && m.shader != null) ? m.shader.name : "<null>";
            string matLower = matName.ToLowerInvariant();
            string shLower = oldSh.ToLowerInvariant();
            string goLower = (sr.gameObject.name ?? "").ToLowerInvariant();

            // Additive DXT1 sprite icons (Sign_Icon sign_0..18, ui_Additive) MUST use additive blending
            // (Queue=Transparent+1) so their black background adds 0 and draws cleanly on top of the Base frame!
            bool isAdditive =
                matLower.Contains("additive") || matLower.EndsWith("_add") || matLower.Contains("_add ") ||
                shLower.Contains("additive") ||
                (goLower.StartsWith("sign") && (m == null || matLower.Contains("add")));

            Material targetMat = (isAdditive && s_SpriteAddMat != null) ? s_SpriteAddMat : s_SpriteAlphaMat;

            // Unity 5.2 SpriteRenderers reference "library/unity default resources : 10754" (Sprites-Default),
            // which moved to unity_builtin_extra in Unity 2022 -> loads as null or broken/opaque material!
            // Always assign our clean-room Adreno-618 FP16 Sprite3D material (Alpha or Additive).
            bool needsFix =
                (m == null) || (m.shader == null) || !m.shader.isSupported ||
                (m.shader == s_UniversalToon3D) || (m.shader == s_UniversalUI) ||
                (oldSh == "Hidden/InternalErrorShader") || (oldSh == "Sprites/Default") ||
                isAdditive;

            if (needsFix)
            {
                sr.sharedMaterial = targetMat;
                if (s_LoggedShaders.Add("SPR|" + sr.gameObject.name + "|" + matName + "|" + oldSh))
                {
                    Debug.Log(string.Format(
                        "[NextDroidShader] SpriteRenderer '{0}' mat='{1}' ({2}) -> '{3}'",
                        sr.gameObject.name, matName, oldSh, targetMat.shader.name));
                }
            }
        }

        public static void EnsureSpriteRenderersAlpha(GameObject root)
        {
            if (root == null) return;
            Initialize();
            EnsureSpriteMaterials();
            if (s_SpriteAlphaMat == null) return;

            SpriteRenderer[] srs = root.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < srs.Length; i++)
            {
                ResolveSpriteRenderer(srs[i]);
            }
        }

        public static void ResolveGameObject(GameObject root)
        {
            if (root == null) return;
            Initialize();

            EnsureSpriteRenderersAlpha(root);

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is SpriteRenderer) continue;
                bool isPtcl = (r is ParticleSystemRenderer) || (r is TrailRenderer) || (r is LineRenderer);
                Material[] mats = r.sharedMaterials;
                if (mats == null) continue;
                string hint = r.isPartOfStaticBatch ? (r.gameObject.name + "[SB]") : r.gameObject.name;
                for (int j = 0; j < mats.Length; j++)
                {
                    ResolveMaterial(mats[j], false, hint, isPtcl);
                }
            }

            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g is UnityEngine.UI.Text caption) NextDroidTextFit.Attach(caption);
                if (g == null) continue;
                Material m = g.material;
                if (m != null && m != Graphic.defaultGraphicMaterial)
                {
                    ResolveMaterial(m, true, g.gameObject.name, false);
                }
            }
        }

        public static void SweepActiveScene()
        {
            Initialize();

            // 1. Resolve all Terrains
            Terrain[] terrains = Terrain.activeTerrains;
            if (terrains != null)
            {
                for (int i = 0; i < terrains.Length; i++)
                {
                    ResolveTerrain(terrains[i]);
                }
            }

            // 2. Resolve global RenderSettings.skybox & per-Camera Skybox components
            if (RenderSettings.skybox != null)
            {
                ResolveSkyboxMaterial(RenderSettings.skybox, "RenderSettings.skybox");
            }
            Skybox[] skyboxes = Object.FindObjectsOfType<Skybox>();
            for (int i = 0; i < skyboxes.Length; i++)
            {
                if (skyboxes[i] != null && skyboxes[i].material != null)
                {
                    ResolveSkyboxMaterial(skyboxes[i].material, skyboxes[i].gameObject.name);
                }
            }

            // 3. Resolve Renderers, SpriteRenderers & ParticleSystems
            Renderer[] renderers = Object.FindObjectsOfType<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (r is SpriteRenderer)
                {
                    ResolveSpriteRenderer((SpriteRenderer)r);
                    continue;
                }
                bool isPtcl = (r is ParticleSystemRenderer) || (r is TrailRenderer) || (r is LineRenderer);
                Material[] mats = r.sharedMaterials;
                if (mats == null) continue;
                string hint = r.isPartOfStaticBatch ? (r.gameObject.name + "[SB]") : r.gameObject.name;
                for (int j = 0; j < mats.Length; j++)
                {
                    ResolveMaterial(mats[j], false, hint, isPtcl);
                }
            }

            // 4. Resolve Projectors (FORCE Projector shaders even if GlobalMat already touched them!)
            Projector[] projectors = Object.FindObjectsOfType<Projector>();
            for (int i = 0; i < projectors.Length; i++)
            {
                Projector proj = projectors[i];
                if (proj == null || proj.material == null) continue;
                Material pm = proj.material;
                if (pm.shader != s_UniversalProjector && pm.shader != s_UniversalProjectorAlpha)
                {
                    s_ResolvedMaterialIds.Remove(pm.GetInstanceID());
                    string mn = (pm.name ?? "").ToLowerInvariant();
                    string gn = (proj.gameObject.name ?? "").ToLowerInvariant();
                    Shader targetProj = (mn.Contains("shadow") || gn.Contains("shadow"))
                        ? s_UniversalProjector
                        : s_UniversalProjectorAlpha;
                    if (targetProj != null)
                    {
                        string oldSh = pm.shader != null ? pm.shader.name : "<null>";
                        pm.shader = targetProj;
                        s_ResolvedMaterialIds.Add(pm.GetInstanceID());
                        if (s_LoggedShaders.Add("PROJ|" + oldSh + "|" + pm.name))
                        {
                            Debug.Log(string.Format(
                                "[NextDroidShader] Projector '{0}' mat='{1}' ({2}) -> '{3}'",
                                proj.gameObject.name, pm.name, oldSh, targetProj.name));
                        }
                    }
                }
            }

            // 5. Resolve UGUI Graphics
            Graphic[] graphics = Object.FindObjectsOfType<Graphic>();
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g is UnityEngine.UI.Text caption) NextDroidTextFit.Attach(caption);
                if (g == null) continue;
                Material m = g.material;
                if (m != null && m != Graphic.defaultGraphicMaterial)
                {
                    ResolveMaterial(m, true, g.gameObject.name, false);
                }
                Material fm = g.materialForRendering;
                if (fm != null && fm != Graphic.defaultGraphicMaterial && fm != m)
                {
                    ResolveMaterial(fm, true, g.gameObject.name, false);
                }
            }

            // 6. Global catch-all for inactive/pooled VFX & assets
            Material[] allMats = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < allMats.Length; i++)
            {
                Material m = allMats[i];
                if (m == null || m == Graphic.defaultGraphicMaterial) continue;
                if (s_ResolvedMaterialIds.Contains(m.GetInstanceID())) continue;
                string mn = (m.name ?? "").ToLowerInvariant();
                bool guessUi = mn.StartsWith("ui") || mn.Contains("bmpfot-") || mn.Contains("font") || mn.Contains("icon");
                bool guessPtcl = mn.Contains("ptcl") || mn.Contains("particle") || mn.StartsWith("ef_") || mn.StartsWith("mt_ef") || mn.Contains("trail") || mn.Contains("beam") || mn.Contains("aura") || mn.Contains("hit");
                ResolveMaterial(m, guessUi, "GlobalMat", guessPtcl);
            }

            // 7. Fix Unity 5.2 legacy bitmap Font CharacterInfo.advance spacing (damage popups & enemy level numbers)
            FixBitmapFonts();
        }
    }
}
