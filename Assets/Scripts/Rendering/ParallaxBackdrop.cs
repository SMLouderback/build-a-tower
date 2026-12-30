using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    /// <summary>
    /// 2.5D parallax: mid city roofs + painted grass and transparent tree
    /// buffers (behind the tower).
    /// </summary>
    public sealed class ParallaxBackdrop : MonoBehaviour
    {
        enum PlateMode
        {
            City,
            GrassOpaque,
            /// <summary>Snow banks: silhouette already keyed in art; do not sky-flood (snow matches sky lum).</summary>
            SnowOpaque,
            TreesAlpha
        }

        [SerializeField] Camera targetCamera;
        [SerializeField] float midLag = 0.72f;
        [SerializeField] float grassLag = 0.97f;
        [SerializeField] float treeLag = 0.985f;
        [Tooltip("World Y where skyline building feet meet the dirt/lobby ground.")]
        [SerializeField] float groundY = 0f;
        [SerializeField] float midMaxHeight = 3.8f;
        [SerializeField] float grassMaxHeight = 1.15f;
        [SerializeField] float treeMaxHeight = 2.8f;
        [SerializeField] float midTargetWidth = 18f;
        [SerializeField] float vegTargetWidth = 22f;
        [SerializeField] float coverageWidth = 140f;
        /// <summary>Overlap fraction so alpha-faded plate edges do not flash sky seams.</summary>
        const float SeamOverlapFraction = 0.12f;
        /// <summary>Plant grass/snow/trees slightly below Floor G so feet seal over underground void.</summary>
        public const float GroundSealEmbedY = 0.08f;

        Transform _rig;
        Transform _mid;
        Transform _grass;
        Transform _grassSnow;
        Transform _trees;
        SpriteRenderer[] _midRenderers;
        SpriteRenderer[] _grassRenderers;
        SpriteRenderer[] _grassSnowRenderers;
        SpriteRenderer[] _treeRenderers;
        float _lastCamX;
        float _midOff;
        float _grassOff;
        float _treeOff;
        float _midTileW = 32f;
        float _grassTileW = 24f;
        float _treeTileW = 24f;
        /// <summary>Full unique-tile strip width — wrap by this, not one tile (avoids pop).</summary>
        float _grassStripPeriod = 120f;
        float _treeStripPeriod = 120f;
        float _treeScale = 1f;
        float _grassScale = 1f;
        float[] _treeWindPhase;
        int[] _treeVariantPick;
        bool[] _treeFlipX;
        float[] _treeScaleMul;
        int[] _grassVariantPick;
        bool[] _grassFlipX;
        float[] _grassScaleMul;
        float _treeWindTime;
        TowerSimulation _sim;
        Season _treeSeason = Season.Summer;
        Season _grassSeason = Season.Summer;
        readonly Dictionary<Season, Sprite[]> _treeSprites = new();
        readonly Dictionary<Season, Sprite[]> _grassSpritesBySeason = new();
        Sprite[] _grassSnowSprites;
        static Material _treeWindMaterial;
        MaterialPropertyBlock _treeWindBlock;
        static readonly int WindOffsetId = Shader.PropertyToID("_WindOffset");
        static readonly int TrunkFracId = Shader.PropertyToID("_TrunkFrac");

        /// <summary>Loaded from Resources so standalone builds include the shader.</summary>
        public const string TreeWindShaderResource = "Shaders/ParallaxTreeWind";

        /// <summary>
        /// Bottom fraction of the tree plate that stays planted (trunk / roots).
        /// Above this, wind sway ramps with a squared falloff toward the tip.
        /// </summary>
        public const float TreeTrunkPlantedFraction = 0.38f;

        /// <summary>
        /// Resources key for the primary near-tree plate of a season. Summer doubles as
        /// the fallback plate when a seasonal plate is missing.
        /// </summary>
        public static string TreeResourceFor(Season season)
        {
            switch (season)
            {
                case Season.Winter: return "Art/Parallax/near_trees_winter";
                case Season.Spring: return "Art/Parallax/near_trees_spring";
                case Season.Fall: return "Art/Parallax/near_trees_fall";
                default: return "Art/Parallax/near_trees";
            }
        }

        /// <summary>
        /// Primary + optional B/C variant keys so tiling can break wallpaper repeats.
        /// Missing variants are skipped at load time.
        /// </summary>
        public static string[] TreeVariantResources(Season season)
        {
            var root = TreeResourceFor(season);
            return new[] { root, root + "_b", root + "_c" };
        }

        /// <summary>Primary grass plate key for a season (summer is the rich green base).</summary>
        public static string GrassResourceFor(Season season)
        {
            switch (season)
            {
                case Season.Winter: return "Art/Parallax/near_grass_winter";
                case Season.Spring: return "Art/Parallax/near_grass_spring";
                case Season.Fall: return "Art/Parallax/near_grass_fall";
                default: return "Art/Parallax/near_grass";
            }
        }

        public static string[] GrassVariantResources(Season season)
        {
            var root = GrassResourceFor(season);
            return new[] { root, root + "_b", root + "_c" };
        }

        public static string[] GrassSnowVariantResources() =>
            new[]
            {
                "Art/Parallax/near_grass_snow",
                "Art/Parallax/near_grass_snow_b",
                "Art/Parallax/near_grass_snow_c"
            };

        /// <summary>
        /// 1 while snowing/blizzard; after blizzard melts with street recovery and hits 0
        /// when street traffic is back to 100%.
        /// </summary>
        public static float GrassSnowCoverAmount(WeatherSystem weather) =>
            weather == null
                ? 0f
                : GrassSnowCoverAmount(weather.Kind, weather.Hangover, weather.StreetTrafficMultiplier);

        public static float GrassSnowCoverAmount(
            WeatherKind kind,
            WeatherHangover hangover,
            float streetTrafficMultiplier)
        {
            if (kind is WeatherKind.Snow or WeatherKind.Blizzard)
                return 1f;
            if (hangover != WeatherHangover.None)
                return Mathf.Clamp01(1f - streetTrafficMultiplier);
            return 0f;
        }

        void Start()
        {
            BindCamera();
            BuildRig();
        }

        void BindCamera()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;
        }

        void BuildRig()
        {
            if (_rig != null) return;
            BindCamera();

            var go = new GameObject("ParallaxRig");
            go.transform.SetParent(transform, false);
            _rig = go.transform;

            _mid = SpawnStrip(
                _rig,
                "MidRoofs",
                sortingOrder: -180,
                resource: "Art/Parallax/mid_roofs",
                fallback: BuildMidFallback,
                maxH: midMaxHeight,
                targetW: midTargetWidth,
                mode: PlateMode.City,
                out _midRenderers,
                out _midTileW);

            var summerGrass = NormalizeBottomAlignedSprites(LoadVariantSprites(
                GrassVariantResources(Season.Summer), PlateMode.GrassOpaque));
            if (summerGrass == null || summerGrass.Length == 0)
                summerGrass = new[] { BuildGrassFallback() };
            _grassSpritesBySeason[Season.Summer] = summerGrass;

            _grass = SpawnVariantStrip(
                _rig,
                "NearGrass",
                sortingOrder: -145,
                variants: summerGrass,
                maxH: grassMaxHeight,
                targetW: vegTargetWidth,
                seed: 41,
                out _grassRenderers,
                out _grassTileW,
                out _grassVariantPick,
                out _grassFlipX,
                out _grassScaleMul,
                settleDownward: false,
                levelHorizon: true);
            if (_grassRenderers != null && _grassRenderers.Length > 0 && _grassRenderers[0] != null)
            {
                _grassScale = Mathf.Abs(_grassRenderers[0].transform.localScale.y);
                _grassStripPeriod = Mathf.Max(_grassTileW, _grassRenderers.Length * _grassTileW);
            }

            _grassSnowSprites = NormalizeBottomAlignedSprites(
                LoadVariantSprites(GrassSnowVariantResources(), PlateMode.SnowOpaque));
            if (_grassSnowSprites != null && _grassSnowSprites.Length > 0)
            {
                _grassSnow = SpawnVariantStrip(
                    _rig,
                    "NearGrassSnow",
                    sortingOrder: -143,
                    variants: _grassSnowSprites,
                    maxH: grassMaxHeight,
                    targetW: vegTargetWidth,
                    seed: 41,
                    out _grassSnowRenderers,
                    out _,
                    out _,
                    out _,
                    out _,
                    settleDownward: false,
                    levelHorizon: true);
                // Match grass tile picks/flips so snow banks align with the turf strip.
                AlignSnowStripToGrass();
                SetGrassSnowCover(0f);
            }

            var summerTrees = LoadVariantSprites(TreeVariantResources(Season.Summer), PlateMode.TreesAlpha);
            if (summerTrees == null || summerTrees.Length == 0)
                summerTrees = new[] { BuildTreesFallback() };
            _treeSprites[Season.Summer] = summerTrees;

            _trees = SpawnVariantStrip(
                _rig,
                "NearTrees",
                sortingOrder: -140,
                variants: summerTrees,
                maxH: treeMaxHeight,
                targetW: vegTargetWidth,
                seed: 73,
                out _treeRenderers,
                out _treeTileW,
                out _treeVariantPick,
                out _treeFlipX,
                out _treeScaleMul,
                settleDownward: true);
            if (_treeRenderers != null && _treeRenderers.Length > 0 && _treeRenderers[0] != null)
            {
                _treeScale = Mathf.Abs(_treeRenderers[0].transform.localScale.y);
                _treeStripPeriod = Mathf.Max(_treeTileW, _treeRenderers.Length * _treeTileW);
                _treeWindPhase = new float[_treeRenderers.Length];
                for (var i = 0; i < _treeWindPhase.Length; i++)
                    _treeWindPhase[i] = i * 1.7f + 0.35f;
            }

            _treeSeason = CurrentSeason();
            _grassSeason = _treeSeason;
            ApplyTreeSeason(_treeSeason);
            ApplyGrassSeason(_grassSeason);

            if (targetCamera != null)
                _lastCamX = targetCamera.transform.position.x;
        }

        void LateUpdate()
        {
            BindCamera();
            if (targetCamera == null || _rig == null) return;

            var cam = targetCamera.transform.position;
            var dx = cam.x - _lastCamX;
            _lastCamX = cam.x;

            _midOff += -dx * midLag;
            _grassOff += -dx * grassLag;
            _treeOff += -dx * treeLag;
            // Mid tiles are identical → one-tile wrap is seamless.
            // Grass/trees are unique variants → wrap by full strip period so a recycle
            // only happens far off-screen (no mid-view skip while panning).
            _midOff = WrapOffset(_midOff, _midTileW);
            _grassOff = WrapOffset(_grassOff, _grassStripPeriod);
            _treeOff = WrapOffset(_treeOff, _treeStripPeriod);

            if (_mid != null) _mid.position = new Vector3(cam.x + _midOff, groundY + 0.15f, 0f);
            if (_grass != null) _grass.position = new Vector3(cam.x + _grassOff, groundY - GroundSealEmbedY, 0f);
            if (_grassSnow != null) _grassSnow.position = new Vector3(cam.x + _grassOff, groundY - GroundSealEmbedY, 0f);
            if (_trees != null) _trees.position = new Vector3(cam.x + _treeOff, groundY - GroundSealEmbedY, 0f);

            var season = CurrentSeason();
            if (season != _treeSeason)
            {
                _treeSeason = season;
                ApplyTreeSeason(season); // hard swap, no crossfade
            }

            if (season != _grassSeason)
            {
                _grassSeason = season;
                ApplyGrassSeason(season);
            }

            ApplyDaylightTint();
            ApplyGrassSnowCover();
            ApplyTreeWind();
        }

        /// <summary>
        /// Peak tip lean in degrees (converted to canopy tip offset). Clear days keep a
        /// light breeze; precip / severe weather uses <see cref="WeatherFx.ProfileFor"/> wind.
        /// </summary>
        public static float TreeWindAmplitudeDegrees(WeatherKind kind)
        {
            var precip = WeatherFx.ProfileFor(kind);
            var calm = kind switch
            {
                WeatherKind.Clear => 0.9f,
                WeatherKind.PartlyCloudy => 1.2f,
                WeatherKind.Cloudy => 1.6f,
                WeatherKind.Rain => 2.8f,
                WeatherKind.Snow => 2.4f,
                WeatherKind.Thunderstorm => 5.5f,
                WeatherKind.Blizzard => 6.5f,
                _ => 1f
            };
            return calm + Mathf.Abs(precip.Wind) * 5f;
        }

        /// <summary>Signed tip lean for one tile; phase keeps the strip from moving in lockstep.</summary>
        public static float TreeWindLeanDegrees(float time, float phase, float amplitudeDegrees) =>
            Mathf.Sin(time * (1.15f + phase * 0.08f) + phase) * amplitudeDegrees;

        /// <summary>
        /// 0 at/below the planted trunk band; 1 at the tip. Squared so only upper limbs sway.
        /// </summary>
        public static float TreeCanopySwayWeight(float normalizedHeight, float trunkFrac = TreeTrunkPlantedFraction)
        {
            trunkFrac = Mathf.Clamp01(trunkFrac);
            var h = Mathf.Clamp01((normalizedHeight - trunkFrac) / Mathf.Max(1e-4f, 1f - trunkFrac));
            return h * h;
        }

        /// <summary>
        /// True when a pixel is generator plate (sky white), not bark/foliage.
        /// Dark wood must never key out — winter trunks are near-black.
        /// </summary>
        public static bool TreeBackgroundIsPlate(Color c)
        {
            if (c.a < 0.08f) return true;
            var lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            var chroma = max - min;
            if (chroma > 0.10f) return false; // bark / foliage
            // Only key light generator backdrop — never dark bark or mid wood.
            return lum > 0.88f;
        }

        void ApplyTreeWind()
        {
            if (_treeRenderers == null || _treeWindPhase == null) return;
            if (!EnsureTreeWindMaterial()) return;

            var sim = Sim();
            var kind = sim?.Weather != null ? sim.Weather.Kind : WeatherKind.Clear;
            var amplitude = TreeWindAmplitudeDegrees(kind);
            // Match precip drift direction so canopies lean into the weather wind.
            var sign = WeatherFx.ProfileFor(kind).Wind < 0f ? -1f : 1f;
            _treeWindTime += Time.deltaTime;
            _treeWindBlock ??= new MaterialPropertyBlock();

            for (var i = 0; i < _treeRenderers.Length; i++)
            {
                var sr = _treeRenderers[i];
                if (sr == null) continue;

                // Trunks stay planted — never rotate the whole plate.
                sr.transform.localRotation = Quaternion.identity;
                if (sr.sharedMaterial != _treeWindMaterial)
                    sr.sharedMaterial = _treeWindMaterial;

                var phase = i < _treeWindPhase.Length ? _treeWindPhase[i] : i;
                var leanDeg = TreeWindLeanDegrees(_treeWindTime, phase, amplitude) * sign;
                var height = sr.sprite != null ? sr.sprite.bounds.size.y : treeMaxHeight;
                // Tip offset ≈ tan(lean) * height; canopy weight handles the vertical falloff.
                var tipOffset = Mathf.Tan(leanDeg * Mathf.Deg2Rad) * height;
                // Mirrored tiles flip local X, so undo that to keep one world direction.
                if (sr.transform.localScale.x < 0f)
                    tipOffset = -tipOffset;

                sr.GetPropertyBlock(_treeWindBlock);
                _treeWindBlock.SetFloat(WindOffsetId, tipOffset);
                _treeWindBlock.SetFloat(TrunkFracId, TreeTrunkPlantedFraction);
                sr.SetPropertyBlock(_treeWindBlock);
            }
        }

        static bool EnsureTreeWindMaterial()
        {
            if (_treeWindMaterial != null) return true;
            var shader = Resources.Load<Shader>(TreeWindShaderResource);
            if (shader == null) return false;
            _treeWindMaterial = new Material(shader)
            {
                name = "ParallaxTreeWind (Runtime)",
                hideFlags = HideFlags.HideAndDontSave
            };
            return true;
        }

        TowerSimulation Sim()
        {
            if (_sim == null) _sim = FindAnyObjectByType<TowerSimulation>();
            return _sim;
        }

        Season CurrentSeason()
        {
            var sim = Sim();
            if (sim == null) return Season.Summer;
            if (sim.Weather != null) return sim.Weather.CurrentSeason;
            var clock = sim.Clock;
            return clock == null
                ? Season.Summer
                : SeasonUtil.FromMonth(GameClock.DateForDayIndex(clock.DayIndex).Month);
        }

        void ApplyTreeSeason(Season season)
        {
            if (_treeRenderers == null) return;
            if (!_treeSprites.TryGetValue(season, out var variants) ||
                variants == null ||
                variants.Length == 0)
            {
                variants = LoadVariantSprites(TreeVariantResources(season), PlateMode.TreesAlpha);
                if (variants == null || variants.Length == 0)
                    _treeSprites.TryGetValue(Season.Summer, out variants);
                _treeSprites[season] = variants;
            }

            if (variants == null || variants.Length == 0) return;
            for (var i = 0; i < _treeRenderers.Length; i++)
            {
                var sr = _treeRenderers[i];
                if (sr == null) continue;
                var pick = _treeVariantPick != null && i < _treeVariantPick.Length
                    ? _treeVariantPick[i] % variants.Length
                    : i % variants.Length;
                var flip = _treeFlipX != null && i < _treeFlipX.Length && _treeFlipX[i];
                var mul = _treeScaleMul != null && i < _treeScaleMul.Length ? _treeScaleMul[i] : 1f;
                sr.sprite = variants[pick];
                var sx = _treeScale * mul * (flip ? -1f : 1f);
                sr.transform.localScale = new Vector3(sx, _treeScale * mul, 1f);
                sr.transform.localRotation = Quaternion.identity;
            }
        }

        void ApplyGrassSeason(Season season)
        {
            if (_grassRenderers == null) return;
            if (!_grassSpritesBySeason.TryGetValue(season, out var variants) ||
                variants == null ||
                variants.Length == 0)
            {
                variants = NormalizeBottomAlignedSprites(
                    LoadVariantSprites(GrassVariantResources(season), PlateMode.GrassOpaque));
                if (variants == null || variants.Length == 0)
                    _grassSpritesBySeason.TryGetValue(Season.Summer, out variants);
                _grassSpritesBySeason[season] = variants;
            }

            if (variants == null || variants.Length == 0) return;
            for (var i = 0; i < _grassRenderers.Length; i++)
            {
                var sr = _grassRenderers[i];
                if (sr == null) continue;
                var pick = _grassVariantPick != null && i < _grassVariantPick.Length
                    ? _grassVariantPick[i] % variants.Length
                    : i % variants.Length;
                var flip = _grassFlipX != null && i < _grassFlipX.Length && _grassFlipX[i];
                var mul = _grassScaleMul != null && i < _grassScaleMul.Length ? _grassScaleMul[i] : 1f;
                sr.sprite = variants[pick];
                var sx = _grassScale * mul * (flip ? -1f : 1f);
                sr.transform.localScale = new Vector3(sx, _grassScale * mul, 1f);
            }
        }

        void AlignSnowStripToGrass()
        {
            if (_grassSnowRenderers == null || _grassRenderers == null) return;
            var n = Mathf.Min(_grassSnowRenderers.Length, _grassRenderers.Length);
            for (var i = 0; i < n; i++)
            {
                var snow = _grassSnowRenderers[i];
                var grass = _grassRenderers[i];
                if (snow == null || grass == null) continue;
                snow.transform.localPosition = grass.transform.localPosition;
                snow.transform.localScale = grass.transform.localScale;
                if (_grassSnowSprites != null && _grassSnowSprites.Length > 0 &&
                    _grassVariantPick != null && i < _grassVariantPick.Length)
                    snow.sprite = _grassSnowSprites[_grassVariantPick[i] % _grassSnowSprites.Length];
            }
        }

        void ApplyGrassSnowCover()
        {
            var weather = Sim()?.Weather;
            SetGrassSnowCover(GrassSnowCoverAmount(weather));
        }

        void SetGrassSnowCover(float cover)
        {
            if (_grassSnowRenderers == null) return;
            cover = Mathf.Clamp01(cover);
            for (var i = 0; i < _grassSnowRenderers.Length; i++)
            {
                var sr = _grassSnowRenderers[i];
                if (sr == null) continue;
                var c = sr.color;
                c.a = cover;
                sr.color = c;
                sr.enabled = cover > 0.02f;
            }
        }

        static Sprite[] LoadVariantSprites(string[] resourceKeys, PlateMode mode)
        {
            if (resourceKeys == null || resourceKeys.Length == 0) return null;
            var list = new List<Sprite>(resourceKeys.Length);
            for (var i = 0; i < resourceKeys.Length; i++)
            {
                var sprite = LoadSprite(resourceKeys[i], mode);
                if (sprite != null)
                    list.Add(sprite);
            }

            return list.Count == 0 ? null : list.ToArray();
        }

        Transform SpawnVariantStrip(
            Transform parent,
            string name,
            int sortingOrder,
            Sprite[] variants,
            float maxH,
            float targetW,
            int seed,
            out SpriteRenderer[] renderers,
            out float tileWorldW,
            out int[] variantPick,
            out bool[] flipX,
            out float[] scaleMul,
            bool settleDownward = false,
            bool levelHorizon = false)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;

            var primary = variants[0];
            var bw = Mathf.Max(0.01f, primary.bounds.size.x);
            var bh = Mathf.Max(0.01f, primary.bounds.size.y);
            var scale = Mathf.Min(maxH / bh, targetW / bw);
            var drawnW = bw * scale;
            tileWorldW = drawnW * (1f - Mathf.Clamp01(SeamOverlapFraction));

            var tiles = Mathf.Max(3, Mathf.CeilToInt(coverageWidth / tileWorldW) + 2);
            if ((tiles & 1) == 0) tiles++;
            var half = tiles / 2;
            renderers = new SpriteRenderer[tiles];
            variantPick = new int[tiles];
            flipX = new bool[tiles];
            scaleMul = new float[tiles];
            var rng = new System.Random(seed);

            for (var i = 0; i < tiles; i++)
            {
                var idx = i - half;
                var tile = new GameObject(name + "_" + idx);
                tile.transform.SetParent(root.transform, false);
                var sr = tile.AddComponent<SpriteRenderer>();

                // Stable-ish shuffle: mix tile index with RNG so neighbors rarely match.
                var pick = (i * 3 + rng.Next(0, variants.Length)) % variants.Length;
                if (i > 0 && pick == variantPick[i - 1] && variants.Length > 1)
                    pick = (pick + 1 + rng.Next(0, variants.Length - 1)) % variants.Length;
                variantPick[i] = pick;
                // Level grass: no mirror — flipped asymmetric hill edges read as hard cutoffs.
                flipX[i] = !levelHorizon && rng.Next(0, 2) == 1;
                scaleMul[i] = levelHorizon ? 1f : (0.90f + (float)rng.NextDouble() * 0.22f);

                sr.sprite = variants[pick];
                sr.color = Color.white;
                sr.sortingOrder = sortingOrder;
                var mul = scaleMul[i];
                var sx = scale * mul * (flipX[i] ? -1f : 1f);
                tile.transform.localScale = new Vector3(sx, scale * mul, 1f);
                // Slight vertical settle so hill/tree feet don't form a ruler line.
                // Ground strips: downward-only so feet never lift above Floor G.
                // levelHorizon: flat grass tops (no scaleMul / yJitter steps).
                float yJitter;
                if (levelHorizon)
                    yJitter = 0f;
                else if (settleDownward)
                    yJitter = -(float)rng.NextDouble() * 0.06f * scale;
                else
                    yJitter = ((float)rng.NextDouble() - 0.5f) * 0.08f * scale;
                tile.transform.localPosition = new Vector3(idx * tileWorldW, yJitter, 0f);
                renderers[i] = sr;
            }

            return root.transform;
        }

        /// <summary>
        /// Shared hill outline + equal texture height so adjacent grass tiles never step.
        /// Alpha comes from variants[0]; shorter plates pad transparent on top (row0 = bottom).
        /// </summary>
        static Sprite[] NormalizeBottomAlignedSprites(Sprite[] variants)
        {
            if (variants == null || variants.Length == 0) return variants;

            var primary = variants[0];
            if (primary == null) return variants;

            var pRect = primary.rect;
            var pW = Mathf.RoundToInt(pRect.width);
            var pH = Mathf.RoundToInt(pRect.height);
            if (pW <= 0 || pH <= 0) return variants;

            Color[] primaryPx;
            try
            {
                primaryPx = primary.texture.GetPixels(
                    Mathf.RoundToInt(pRect.x),
                    Mathf.RoundToInt(pRect.y),
                    pW,
                    pH);
            }
            catch (UnityException)
            {
                return variants;
            }

            var result = new Sprite[variants.Length];
            result[0] = primary;

            for (var i = 1; i < variants.Length; i++)
            {
                var sp = variants[i];
                if (sp == null)
                {
                    result[i] = null;
                    continue;
                }

                var rect = sp.rect;
                var w = Mathf.RoundToInt(rect.width);
                var h = Mathf.RoundToInt(rect.height);
                Color[] src;
                try
                {
                    src = sp.texture.GetPixels(
                        Mathf.RoundToInt(rect.x),
                        Mathf.RoundToInt(rect.y),
                        w,
                        h);
                }
                catch (UnityException)
                {
                    result[i] = sp;
                    continue;
                }

                var dstW = pW;
                var dstH = pH;
                var dst = new Color[dstW * dstH];
                for (var y = 0; y < dstH; y++)
                for (var x = 0; x < dstW; x++)
                {
                    var pi = y * pW + x;
                    var pA = primaryPx[pi].a;
                    if (pA < 0.08f)
                    {
                        dst[pi] = Color.clear;
                        continue;
                    }

                    Color c;
                    if (x < w && y < h)
                    {
                        c = src[y * w + x];
                        if (c.a < 0.08f)
                            c = primaryPx[pi];
                    }
                    else
                        c = primaryPx[pi];

                    c.a = 1f;
                    dst[pi] = c;
                }

                var tex = new Texture2D(dstW, dstH, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                tex.SetPixels(dst);
                tex.Apply(false, false);
                result[i] = Sprite.Create(
                    tex,
                    new Rect(0, 0, dstW, dstH),
                    new Vector2(0.5f, 0f),
                    primary.pixelsPerUnit);
            }

            return result;
        }

        void ApplyDaylightTint()
        {
            var sim = Sim();
            var clock = sim?.Clock;
            var sky = DayNightSky.ColorAt(clock);
            var dayAmt = Mathf.Clamp01(
                Vector3.Dot(new Vector3(sky.r, sky.g, sky.b), new Vector3(0.3f, 0.5f, 0.2f)) /
                0.75f);
            var midTint = Color.Lerp(
                new Color(0.40f, 0.38f, 0.36f, 1f),
                new Color(1.08f, 1.04f, 0.98f, 1f),
                dayAmt);
            var summerVegTint = Color.Lerp(
                new Color(0.22f, 0.32f, 0.18f, 1f),
                new Color(0.55f, 0.72f, 0.38f, 1f),
                dayAmt);
            // Seasonal grass/tree plates carry their own hue — only summer gets the green multiply.
            var neutralVegTint = Color.Lerp(
                new Color(0.30f, 0.30f, 0.34f, 1f),
                new Color(0.80f, 0.80f, 0.76f, 1f),
                dayAmt);
            var grassTint = _grassSeason == Season.Summer ? summerVegTint : neutralVegTint;
            var treeTint = _treeSeason == Season.Summer ? summerVegTint : neutralVegTint;

            // Weather darkens / desaturates the backdrop like the sky (no lightning flash on
            // the backdrop itself: WeatherFx owns the flash overlay).
            var kind = sim?.Weather != null ? sim.Weather.Kind : WeatherKind.Clear;
            midTint = DayNightSky.ApplyWeather(midTint, kind);
            grassTint = DayNightSky.ApplyWeather(grassTint, kind);
            treeTint = DayNightSky.ApplyWeather(treeTint, kind);

            SetTint(_midRenderers, midTint);
            SetTint(_grassRenderers, grassTint);
            SetTint(_treeRenderers, treeTint);
            // Snow banks stay white; only modulate RGB from daylight/weather, keep alpha from cover.
            if (_grassSnowRenderers != null)
            {
                var snowTint = DayNightSky.ApplyWeather(
                    Color.Lerp(
                        new Color(0.70f, 0.72f, 0.78f, 1f),
                        new Color(0.96f, 0.97f, 1f, 1f),
                        dayAmt),
                    kind);
                for (var i = 0; i < _grassSnowRenderers.Length; i++)
                {
                    var sr = _grassSnowRenderers[i];
                    if (sr == null) continue;
                    snowTint.a = sr.color.a;
                    sr.color = snowTint;
                }
            }
        }

        static void SetTint(SpriteRenderer[] renderers, Color tint)
        {
            if (renderers == null) return;
            for (var i = 0; i < renderers.Length; i++)
                if (renderers[i] != null)
                    renderers[i].color = tint;
        }

        /// <summary>
        /// Keep parallax lag offset in ±period/2. Use full strip period for unique
        /// grass/tree tiles so a wrap never pops mid-view art.
        /// </summary>
        public static float WrapOffset(float x, float period)
        {
            period = Mathf.Max(1f, period);
            var half = period * 0.5f;
            while (x > half) x -= period;
            while (x < -half) x += period;
            return x;
        }

        Transform SpawnStrip(
            Transform parent,
            string name,
            int sortingOrder,
            string resource,
            System.Func<Sprite> fallback,
            float maxH,
            float targetW,
            PlateMode mode,
            out SpriteRenderer[] renderers,
            out float tileWorldW)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;

            var sprite = resource != null ? LoadSprite(resource, mode) : null;
            if (sprite == null)
                sprite = fallback();

            var bw = Mathf.Max(0.01f, sprite.bounds.size.x);
            var bh = Mathf.Max(0.01f, sprite.bounds.size.y);
            var scale = Mathf.Min(maxH / bh, targetW / bw);
            var drawnW = bw * scale;
            // Spacing shorter than drawn width → overlap covers FadeSeamEdges holes.
            tileWorldW = drawnW * (1f - Mathf.Clamp01(SeamOverlapFraction));

            var tiles = Mathf.Max(3, Mathf.CeilToInt(coverageWidth / tileWorldW) + 2);
            if ((tiles & 1) == 0) tiles++;
            var half = tiles / 2;
            renderers = new SpriteRenderer[tiles];
            for (var i = 0; i < tiles; i++)
            {
                var idx = i - half;
                var tile = new GameObject(name + "_" + idx);
                tile.transform.SetParent(root.transform, false);
                var sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = Color.white;
                sr.sortingOrder = sortingOrder;
                tile.transform.localScale = new Vector3(scale, scale, 1f);
                tile.transform.localPosition = new Vector3(idx * tileWorldW, 0f, 0f);
                renderers[i] = sr;
            }

            return root.transform;
        }

        static Sprite LoadSprite(string path, PlateMode mode)
        {
            byte[] png = null;
            var ta = Resources.Load<TextAsset>(path);
            if (ta != null) png = ta.bytes;
            if (png == null || png.Length < 32)
            {
                var srcTex = Resources.Load<Texture2D>(path);
                if (srcTex == null) return null;
                try { png = srcTex.EncodeToPNG(); }
                catch (UnityException) { return null; }
            }

            if (png == null || png.Length < 32) return null;
            var runtime = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!runtime.LoadImage(png, false)) return null;

            var px = runtime.GetPixels();
            var w = runtime.width;
            var h = runtime.height;

            if (mode == PlateMode.City)
            {
                FloodClearSkyFromTop(px, w, h);
                FloodClearGroundBarFromBottom(px, w, h);
                RemoveSmallBlobs(px, w, h, maxPixels: Mathf.Max(40, w * h / 2500));
                FadeSeamEdges(px, w, h);
                ForceOpaqueWhereVisible(px);
            }
            else if (mode == PlateMode.GrassOpaque)
            {
                // Opaque grass tiles butt/overlap; clear plate sky then seal feet.
                FloodClearSkyFromTop(px, w, h);
                FloodClearGrassPlateSky(px, w, h);
                ForceOpaqueWhereVisible(px);
                ScrubResidualPlateWhite(px);
                SealGrassPlateFeet(px, w, h);
            }
            else if (mode == PlateMode.SnowOpaque)
            {
                // Generator already cleared plate sky; sky-flood would eat the snow bank.
                ForceOpaqueWhereVisible(px);
                SealGrassPlateFeet(px, w, h);
            }
            else // TreesAlpha
            {
                KeyTreeBackground(px, w, h);
                FadeSeamEdges(px, w, h);
                // Keep alpha — city/grass show through canopy gaps.
            }

            var hasBounds = TryContentBounds(px, w, h, out var minX, out var minY, out var maxX, out var maxY);
            if (hasBounds && mode == PlateMode.TreesAlpha)
            {
                // Keep full plate width so every season tiles with identical width/spacing.
                minX = 0;
                maxX = w - 1;
            }

            if (!hasBounds)
            {
                runtime.SetPixels(px);
                runtime.Apply(false, false);
                return Sprite.Create(
                    runtime,
                    new Rect(0, 0, w, h),
                    new Vector2(0.5f, 0f),
                    64f);
            }

            minX = Mathf.Max(0, minX - 1);
            minY = Mathf.Max(0, minY - 1);
            maxX = Mathf.Min(w - 1, maxX + 1);
            maxY = Mathf.Min(h - 1, maxY + 1);
            var cw = maxX - minX + 1;
            var ch = maxY - minY + 1;
            var cropped = new Color[cw * ch];
            for (var y = 0; y < ch; y++)
            for (var x = 0; x < cw; x++)
                cropped[y * cw + x] = px[(minY + y) * w + (minX + x)];

            var croppedTex = new Texture2D(cw, ch, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            croppedTex.SetPixels(cropped);
            croppedTex.Apply(false, false);
            Object.Destroy(runtime);

            return Sprite.Create(
                croppedTex,
                new Rect(0, 0, cw, ch),
                new Vector2(0.5f, 0f),
                64f);
        }

        static void ForceOpaqueWhereVisible(Color[] px)
        {
            for (var i = 0; i < px.Length; i++)
            {
                if (px[i].a < 0.08f) continue;
                var c = px[i];
                c.a = 1f;
                px[i] = c;
            }
        }

        /// <summary>
        /// Residual near-white plate wedges left after sky floods (not green/brown).
        /// </summary>
        public static bool IsResidualPlateWhite(Color c)
        {
            if (c.a < 0.08f) return false;
            var lum = c.r * 0.30f + c.g * 0.59f + c.b * 0.11f;
            var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            var chroma = max - min;
            return lum > 0.90f && chroma < 0.12f;
        }

        static void ScrubResidualPlateWhite(Color[] px)
        {
            for (var i = 0; i < px.Length; i++)
            {
                if (IsResidualPlateWhite(px[i]))
                    px[i] = Color.clear;
            }
        }

        /// <summary>
        /// Drop generator white / near-white plates from tree strips.
        /// Dark bark and mid wood stay — winter silhouettes are mostly dark.
        /// </summary>
        static void KeyTreeBackground(Color[] px, int w, int h)
        {
            FloodClear(px, w, h, TreeBackgroundIsPlate, seedTop: true, seedBottom: true);
            // Enclosed white plate pockets (between canopies).
            for (var i = 0; i < px.Length; i++)
            {
                if (TreeBackgroundIsPlate(px[i]))
                    px[i] = Color.clear;
            }
        }

        static bool TryContentBounds(
            Color[] px, int w, int h,
            out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = w;
            minY = h;
            maxX = -1;
            maxY = -1;
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (px[y * w + x].a < 0.08f) continue;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }

            return maxX >= minX && maxY >= minY;
        }

        static void FloodClearSkyFromTop(Color[] px, int w, int h)
        {
            bool IsSky(Color c)
            {
                if (c.a < 0.05f) return true;
                var lum = c.r * 0.30f + c.g * 0.59f + c.b * 0.11f;
                var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                var chroma = max - min;
                if (lum > 0.78f && chroma < 0.18f) return true;
                if (lum > 0.55f && c.b > c.r + 0.02f && c.b > 0.45f) return true;
                if (lum > 0.72f && chroma < 0.08f) return true;
                return false;
            }

            FloodClear(px, w, h, IsSky, seedTop: true, seedBottom: false);
        }

        /// <summary>
        /// Clear near-white / cream / light-tan plate backdrop from grass PNGs
        /// (winterized sky fill). Does not clear green grass or brown soil.
        /// </summary>
        static void FloodClearGrassPlateSky(Color[] px, int w, int h)
        {
            bool IsPlateSky(Color c)
            {
                if (c.a < 0.05f) return true;
                // Green grass — keep.
                if (c.g > c.r + 0.08f && c.g > c.b + 0.08f) return false;
                var lum = c.r * 0.30f + c.g * 0.59f + c.b * 0.11f;
                // Brown soil — keep (darker earth tones).
                if (lum < 0.48f) return false;
                var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                var chroma = max - min;
                // Near-white / light gray plate.
                if (lum > 0.78f && chroma < 0.18f) return true;
                if (lum > 0.72f && chroma < 0.08f) return true;
                // Cream / light-tan winterized sky (warm, high-ish lum, modest chroma).
                if (lum > 0.58f && chroma < 0.32f &&
                    c.r > 0.52f && c.g > 0.40f &&
                    c.r >= c.g - 0.06f && c.r >= c.b - 0.02f &&
                    c.b < c.r + 0.02f)
                    return true;
                return false;
            }

            FloodClear(px, w, h, IsPlateSky, seedTop: true, seedBottom: false, seedSides: true);
        }

        /// <summary>
        /// Force bottom rows fully opaque so soft-alpha feet never show sky hairlines.
        /// </summary>
        static void SealGrassPlateFeet(Color[] px, int w, int h)
        {
            var soil = new Color(0.22f, 0.16f, 0.10f, 1f);
            var rows = Mathf.Min(3, h);
            for (var y = 0; y < rows; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var i = y * w + x;
                    if (px[i].a < 0.08f) continue;
                    var c = px[i];
                    c.a = 1f;
                    px[i] = c;
                }

                for (var x = 0; x < w; x++)
                {
                    var i = y * w + x;
                    if (px[i].a >= 0.08f) continue;
                    var filled = false;
                    for (var d = 1; d < w; d++)
                    {
                        var right = x + d;
                        if (right < w && px[y * w + right].a >= 0.08f)
                        {
                            var n = px[y * w + right];
                            n.a = 1f;
                            px[i] = n;
                            filled = true;
                            break;
                        }

                        var left = x - d;
                        if (left >= 0 && px[y * w + left].a >= 0.08f)
                        {
                            var n = px[y * w + left];
                            n.a = 1f;
                            px[i] = n;
                            filled = true;
                            break;
                        }
                    }

                    if (!filled)
                        px[i] = soil;
                }
            }
        }

        static void FloodClearGroundBarFromBottom(Color[] px, int w, int h)
        {
            // Flat dark/grey bar baked under many skyline plates (the "grey box").
            bool IsBar(Color c)
            {
                if (c.a < 0.05f) return true;
                var lum = c.r * 0.30f + c.g * 0.59f + c.b * 0.11f;
                var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                var chroma = max - min;
                return lum < 0.38f && chroma < 0.10f;
            }

            FloodClear(px, w, h, IsBar, seedTop: false, seedBottom: true);
        }

        static void FloodClear(
            Color[] px, int w, int h,
            System.Func<Color, bool> match,
            bool seedTop,
            bool seedBottom,
            bool seedSides = false)
        {
            var visit = new bool[w * h];
            var q = new Queue<int>();
            void TryEnq(int x, int y)
            {
                if ((uint)x >= w || (uint)y >= h) return;
                var i = y * w + x;
                if (visit[i] || !match(px[i])) return;
                visit[i] = true;
                q.Enqueue(i);
            }

            for (var x = 0; x < w; x++)
            {
                if (seedTop)
                {
                    TryEnq(x, h - 1);
                    TryEnq(x, h - 2);
                }

                if (seedBottom)
                {
                    TryEnq(x, 0);
                    TryEnq(x, 1);
                }
            }

            if (seedSides)
            {
                for (var y = 0; y < h; y++)
                {
                    TryEnq(0, y);
                    TryEnq(1, y);
                    TryEnq(w - 1, y);
                    TryEnq(w - 2, y);
                }
            }

            while (q.Count > 0)
            {
                var i = q.Dequeue();
                px[i] = Color.clear;
                var x = i % w;
                var y = i / w;
                TryEnq(x + 1, y);
                TryEnq(x - 1, y);
                TryEnq(x, y + 1);
                TryEnq(x, y - 1);
            }
        }

        /// <summary>
        /// Drop floating specks / tiny disconnected fragments above the skyline.
        /// </summary>
        static void RemoveSmallBlobs(Color[] px, int w, int h, int maxPixels)
        {
            var visit = new bool[w * h];
            var q = new Queue<int>();
            var blob = new List<int>(256);

            for (var i = 0; i < px.Length; i++)
            {
                if (visit[i] || px[i].a < 0.08f) continue;
                blob.Clear();
                q.Enqueue(i);
                visit[i] = true;
                while (q.Count > 0)
                {
                    var cur = q.Dequeue();
                    blob.Add(cur);
                    var x = cur % w;
                    var y = cur / w;
                    for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        var nx = x + dx;
                        var ny = y + dy;
                        if ((uint)nx >= w || (uint)ny >= h) continue;
                        var ni = ny * w + nx;
                        if (visit[ni] || px[ni].a < 0.08f) continue;
                        visit[ni] = true;
                        q.Enqueue(ni);
                    }
                }

                if (blob.Count <= maxPixels)
                {
                    for (var b = 0; b < blob.Count; b++)
                        px[blob[b]] = Color.clear;
                }
            }
        }

        /// <summary>
        /// Fade plate L/R edges so tiled seams don't show cut-off half-buildings.
        /// </summary>
        static void FadeSeamEdges(Color[] px, int w, int h)
        {
            var fade = Mathf.Clamp(w / 12, 24, 96);
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < fade; x++)
                {
                    var t = x / (float)fade;
                    var i = y * w + x;
                    var c = px[i];
                    c.a *= t * t;
                    if (c.a < 0.08f) c = Color.clear;
                    px[i] = c;
                }

                for (var x = 0; x < fade; x++)
                {
                    var t = x / (float)fade;
                    var i = y * w + (w - 1 - x);
                    var c = px[i];
                    c.a *= t * t;
                    if (c.a < 0.08f) c = Color.clear;
                    px[i] = c;
                }
            }
        }

        static Sprite BuildMidFallback()
        {
            const int w = 512;
            const int h = 80;
            var px = new Color[w * h];
            for (var i = 0; i < px.Length; i++) px[i] = Color.clear;
            var rng = new System.Random(11);
            for (var b = 0; b < 28; b++)
            {
                var bx = rng.Next(0, w - 40);
                var bw = rng.Next(18, 48);
                var bh = rng.Next(24, 72);
                var c = new Color(0.55f, 0.48f, 0.40f, 1f);
                for (var y = 0; y < bh; y++)
                for (var x = bx; x < bx + bw && x < w; x++)
                    px[y * w + x] = Color.Lerp(c, Color.black, y / (float)bh * 0.35f);
            }

            return FromPixels(px, w, h, "mid_fb");
        }

        static Sprite BuildGrassFallback()
        {
            const int w = 640;
            const int h = 96;
            var px = new Color[w * h];
            var soil = new Color(0.22f, 0.16f, 0.10f, 1f);
            var grassA = new Color(0.30f, 0.46f, 0.20f, 1f);
            var grassB = new Color(0.38f, 0.56f, 0.24f, 1f);
            var grassC = new Color(0.24f, 0.38f, 0.16f, 1f);
            for (var y = 0; y < h; y++)
            {
                var t = y / (float)Mathf.Max(1, h - 1);
                for (var x = 0; x < w; x++)
                {
                    var wave = 0.5f + 0.5f * Mathf.Sin(x * 0.07f + y * 0.2f);
                    var c = Color.Lerp(grassC, Color.Lerp(grassA, grassB, wave), t);
                    if (y < 3) c = Color.Lerp(soil, c, y / 3f);
                    if (y > h - 4 && ((x + y * 3) % 5 == 0))
                        c = grassB;
                    px[y * w + x] = c;
                }
            }

            return FromPixels(px, w, h, "grass_fb");
        }

        static Sprite BuildTreesFallback()
        {
            const int w = 640;
            const int h = 160;
            var px = new Color[w * h];
            for (var i = 0; i < px.Length; i++) px[i] = Color.clear;

            var leafDeep = new Color(0.10f, 0.22f, 0.09f, 1f);
            var leafMid = new Color(0.16f, 0.32f, 0.12f, 1f);
            var leafLit = new Color(0.26f, 0.44f, 0.18f, 1f);
            var trunkDk = new Color(0.20f, 0.12f, 0.07f, 1f);
            var trunkMd = new Color(0.32f, 0.20f, 0.11f, 1f);
            var rng = new System.Random(23);
            const int baseY = 4;

            void PlotDisk(int cx, int cy, int rx, int ry, Color col, float soft = 0.85f)
            {
                for (var y = cy - ry; y <= cy + ry; y++)
                for (var x = cx - rx; x <= cx + rx; x++)
                {
                    if ((uint)x >= w || (uint)y >= h) continue;
                    var nx = (x - cx) / (float)Mathf.Max(1, rx);
                    var ny = (y - cy) / (float)Mathf.Max(1, ry);
                    var d = nx * nx + ny * ny;
                    if (d > 1f) continue;
                    var i = y * w + x;
                    if (d > soft && px[i].a > 0.1f && px[i].r + px[i].g < 0.6f)
                        continue;
                    var shade = Mathf.Lerp(1.1f, 0.75f, d);
                    var put = new Color(col.r * shade, col.g * shade, col.b * shade, 1f);
                    if (px[i].a < 0.1f || put.g >= px[i].g)
                        px[i] = put;
                }
            }

            void DrawTree(int cx, int by, int height, int spread)
            {
                var trunkH = Mathf.Max(8, height / 3);
                var trunkW = Mathf.Max(2, spread / 10);
                for (var y = by; y < by + trunkH; y++)
                for (var x = cx - trunkW; x <= cx + trunkW; x++)
                {
                    if ((uint)x >= w || (uint)y >= h) continue;
                    px[y * w + x] = ((x + y) & 1) == 0 ? trunkMd : trunkDk;
                }

                var cy = by + trunkH + spread / 3;
                PlotDisk(cx, cy, spread, (int)(spread * 0.85f), leafDeep, 0.9f);
                PlotDisk(cx - spread / 3, cy + spread / 5, spread * 2 / 3, spread * 2 / 3, leafMid, 0.88f);
                PlotDisk(cx + spread / 3, cy + spread / 6, spread * 2 / 3, spread * 2 / 3, leafMid, 0.88f);
                PlotDisk(cx, cy + spread / 2, spread / 2, spread / 2, leafLit, 0.86f);
            }

            for (var i = 0; i < 14; i++)
                DrawTree(rng.Next(12, w - 12), baseY, rng.Next(h / 2, h - 6), rng.Next(18, 30));
            for (var i = 0; i < 18; i++)
                DrawTree(rng.Next(8, w - 8), baseY, rng.Next(h / 3, (int)(h * 0.65f)), rng.Next(12, 22));
            for (var i = 0; i < 30; i++)
            {
                var cx = rng.Next(4, w - 4);
                var ry = rng.Next(5, 11);
                var rx = rng.Next(7, 16);
                PlotDisk(cx, baseY + ry / 3, rx, ry, leafMid, 0.92f);
            }

            return FromPixels(px, w, h, "trees_fb");
        }

        static Sprite FromPixels(Color[] px, int w, int h, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                name = name
            };
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 32f);
        }

        public static void EnsureInScene()
        {
            if (FindAnyObjectByType<ParallaxBackdrop>() != null) return;
            new GameObject("ParallaxBackdrop").AddComponent<ParallaxBackdrop>();
        }
    }
}
