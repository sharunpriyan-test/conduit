using UnityEngine;
using UnityEngine.Rendering;

namespace HolidayMaintenance
{
    // Stored values are stable across releases. Value 1 was retired in 0.2.6.
    internal enum DisplayStyle { PixelArt = 0, Ascii = 2 }

    [RequireComponent(typeof(Camera))]
    internal sealed partial class GameplayDisplay : MonoBehaviour
    {
        internal const int LetterLayer = 7;
        private const CameraEvent ComposeEvent = CameraEvent.BeforeForwardOpaque;
        private static readonly int DepthId = Shader.PropertyToID("_DuctDepth");
        private static readonly int ViewportId = Shader.PropertyToID("_DuctViewport");
        private readonly CommandBuffer letterDepth = new CommandBuffer { name = "Route occlusion" };
        private Vector2 visible = Vector2.one;
        private const int SampleCells = 0, DrawGlyphs = 1, DrawAsciiDirect = 2;
        private const int AtlasWidth = 96, AtlasHeight = 144;
        private const RenderTextureFormat CellFormat = RenderTextureFormat.ARGB32;
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        private static readonly int StressId = Shader.PropertyToID("_Stress");
        private static readonly int DamageId = Shader.PropertyToID("_Damage");
        private static readonly int MistId = Shader.PropertyToID("_Mist");
        private static readonly int ColdId = Shader.PropertyToID("_Cold");
        private static readonly int FidelityId = Shader.PropertyToID("_Fidelity");
        private static readonly int CellsId = Shader.PropertyToID("_Cells");
        private static readonly int AtlasId = Shader.PropertyToID("_GlyphAtlas");
        private Camera sceneCamera, presentationCamera;
        private Material asciiMaterial, pixelMaterial, presentationMaterial;
        private Texture2D glyphAtlas;
        private RenderTexture scene, cells, pixels;
        private CommandBuffer presentation;
        private Vector2Int glyphGrid;
        private int displayWidth, displayHeight, activeRenderScale;
        private bool performanceActive, cellPassSupported;
        private DisplayStyle stylePreference;
        private bool performanceMode;
        private int requestedScale = 100;
        internal DisplayStyle Style
        {
            get => stylePreference;
            set { if (value != stylePreference) { stylePreference = value; ResetPacing(); } }
        }
        internal bool PerformanceMode
        {
            get => performanceMode;
            set { if (value != performanceMode) { performanceMode = value; ResetPacing(); } }
        }
        internal int RenderScale
        {
            get => requestedScale;
            set { if (value != requestedScale) { requestedScale = value; ResetPacing(); } }
        }
        internal DisplayStyle ActiveStyle { get; private set; }
        internal bool IsAscii => ActiveStyle == DisplayStyle.Ascii;
        internal Vector2Int SceneResolution => new Vector2Int(scene.width, scene.height);
        internal Vector2Int GlyphResolution => IsAscii ? glyphGrid : Vector2Int.zero;
        internal static DisplayStyle FromSavedValue(int value) =>
            value == (int)DisplayStyle.Ascii ? DisplayStyle.Ascii : DisplayStyle.PixelArt;

        internal static DisplayStyle Toggle(DisplayStyle style) =>
            style == DisplayStyle.PixelArt ? DisplayStyle.Ascii : DisplayStyle.PixelArt;

        internal static DisplayStyle Resolve(DisplayStyle requested, bool canDrawPixels, bool canDrawAscii) =>
            canDrawAscii && (requested == DisplayStyle.Ascii || !canDrawPixels)
                ? DisplayStyle.Ascii : DisplayStyle.PixelArt;

        internal DisplayStyle Effective(DisplayStyle requested) =>
            Resolve(requested, pixelMaterial != null, glyphAtlas != null);
        internal static string NameOf(DisplayStyle style) => style == DisplayStyle.Ascii ? "ASCII" : "Pixel Art";
        internal string RendererName(DisplayStyle requested) =>
            pixelMaterial == null && glyphAtlas == null ? "Basic pixels" : NameOf(Effective(requested));
        internal string Fallback(DisplayStyle requested)
        {
            if (Effective(requested) != requested || (pixelMaterial == null && glyphAtlas == null))
                return NameOf(requested) + " unavailable. Using " + RendererName(requested) + ".";
            if (requested == DisplayStyle.Ascii && (!cellPassSupported || (IsAscii && cells == null)))
                return "ASCII is using direct rendering on this device.";
            return null;
        }

        internal static Vector2Int SceneSize(int width, int height, DisplayStyle style, bool performance, int scale, out int block)
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            if (style == DisplayStyle.Ascii)
            {
                block = 1;
                int h = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(height, performance ? 200 : 252) * (scale * .01f)));
                return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt((float)h * width / height)), h);
            }
            // Preserve an integer pixel pitch. Never trade away the last 144 scene rows for speed.
            float rows = (performance ? 184 : 252) * (scale * .01f);
            block = Mathf.Clamp(Mathf.RoundToInt(height / rows), 1, Mathf.Max(1, height / 144));
            return new Vector2Int((width + block - 1) / block, (height + block - 1) / block);
        }

        internal static int NextScale(int height, DisplayStyle style, bool performance, int scale, int direction)
        {
            if (direction == 0) return scale;
            int step = direction > 0 ? 10 : -10;
            SceneSize(1, height, style, performance, scale, out int current);
            for (int s = scale + step; s >= 50 && s <= 100; s += step)
            {
                if (style == DisplayStyle.Ascii) return s;
                SceneSize(1, height, style, performance, s, out int block);
                if (block == current) continue;
                // Store the highest scale representing this block size, including 100% at the top.
                while (s < 100)
                {
                    SceneSize(1, height, style, performance, s + 10, out int finer);
                    if (finer != block) break;
                    s += 10;
                }
                return s;
            }
            return scale;
        }

        internal void ResetPacing()
        {
            headroom = pacingFrames = scaleReduction = 0;
            pacingSeconds = 0;
        }
        internal float Stress;
        internal float Damage;
        internal float Cold, Mist;
        private int scaleReduction;
        private float pacingSeconds;
        private int pacingFrames, headroom;

        internal void Adapt(float dt, int target)
        {
            if (dt <= 0 || dt > .25f || !Application.isFocused) return;
            if (Stress > .1f || Damage > .01f || Cold > .01f)
            {
                pacingFrames = headroom = 0;
                pacingSeconds = 0;
                return;
            }
            pacingSeconds += dt;
            pacingFrames++;
            if (pacingSeconds < 2.5f) return;
            float rate = pacingFrames / pacingSeconds;
            pacingFrames = 0;
            pacingSeconds = 0;
            SampleRate(rate, target);
        }

        private void SampleRate(float rate, int target)
        {
            if (rate < target * .78f)
            {
                int next = NextScale(Screen.height, Effective(Style), PerformanceMode, RenderScale - scaleReduction, -1);
                scaleReduction = Mathf.Clamp(RenderScale - next, 0, 30);
                headroom = 0;
            }
            else if (rate > target * .945f && ++headroom >= 3)
            {
                int next = NextScale(Screen.height, Effective(Style), PerformanceMode, RenderScale - scaleReduction, 1);
                scaleReduction = Mathf.Max(0, RenderScale - next);
                headroom = 0;
            }
            else if (rate < target * .945f) headroom = 0;
        }
        internal float Fidelity = 1;

        private void Awake()
        {
            sceneCamera = GetComponent<Camera>();
            asciiMaterial = LoadMaterial("AsciiDisplay");
            pixelMaterial = LoadMaterial("PixelArtDisplay");
            cellPassSupported = SystemInfo.SupportsRenderTextureFormat(CellFormat);
            byte[] glyphs = Resources.Load<TextAsset>("Vent/AsciiGlyphs")?.bytes;
            if (asciiMaterial != null && glyphs?.Length == AtlasWidth * AtlasHeight &&
                SystemInfo.SupportsTextureFormat(TextureFormat.R8))
            {
                glyphAtlas = new Texture2D(AtlasWidth, AtlasHeight, TextureFormat.R8, false, true)
                {
                    name = "Monochrome ASCII atlas",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                glyphAtlas.LoadRawTextureData(glyphs);
                glyphAtlas.Apply(false, true);
                asciiMaterial.SetTexture(AtlasId, glyphAtlas);
            }

            var output = new GameObject("Gameplay display");
            output.transform.SetParent(transform, false);
            presentationCamera = output.AddComponent<Camera>();
            presentationCamera.depth = sceneCamera.depth + 1;
            presentationCamera.clearFlags = CameraClearFlags.Nothing;
            sceneCamera.cullingMask &= ~(1 << LetterLayer);
            presentationCamera.cullingMask = 1 << LetterLayer;
            presentationCamera.renderingPath = RenderingPath.Forward;
            presentationCamera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, letterDepth);
            presentationCamera.allowHDR = false;
            presentationCamera.allowMSAA = false;
            presentationCamera.useOcclusionCulling = false;
            presentation = new CommandBuffer { name = "Gameplay composition" };
            presentationCamera.AddCommandBuffer(ComposeEvent, presentation);
            RefreshDisplay(Screen.width, Screen.height);
        }

        private static Material LoadMaterial(string resource)
        {
            Shader shader = Resources.Load<Shader>("Vent/" + resource);
            return shader != null && shader.isSupported ? new Material(shader) : null;
        }

        internal void CopyLastScene(RenderTexture target)
        {
            if (pixels != null && pixels.IsCreated()) Graphics.Blit(pixels, target, visible, Vector2.zero);
            else if (cells != null && cells.IsCreated()) Graphics.Blit(cells, target, asciiMaterial, DrawGlyphs);
            else if (IsAscii && scene != null && scene.IsCreated()) Graphics.Blit(scene, target, asciiMaterial, DrawAsciiDirect);
            else { RenderCapture(target); return; }
            CaptureLetters(target);
        }

        internal void SetRendering(bool visible)
        {
            sceneCamera.enabled = presentationCamera.enabled = visible;
        }

        private void LateUpdate()
        {
            RefreshDisplay(Screen.width, Screen.height);
            SyncProjection();
            UpdateEffect();
        }

        private void SyncProjection()
        {
            presentationCamera.nearClipPlane = sceneCamera.nearClipPlane;
            presentationCamera.farClipPlane = sceneCamera.farClipPlane;
            presentationCamera.fieldOfView = sceneCamera.fieldOfView;
            presentationCamera.aspect = sceneCamera.aspect;
        }

        // Offscreen captures already have their color. Only composite depth-tested lettering.
        private void CaptureLetters(RenderTexture target)
        {
            presentationCamera.RemoveCommandBuffer(ComposeEvent, presentation);
            try
            {
                presentationCamera.targetTexture = target;
                SyncProjection();
                presentationCamera.Render();
            }
            finally
            {
                presentationCamera.targetTexture = null;
                presentationCamera.AddCommandBuffer(ComposeEvent, presentation);
            }
        }

        private void RefreshDisplay(int width, int height)
        {
            if (scene != null && (width <= 0 || height <= 0)) return;
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            if (width != displayWidth || height != displayHeight) ResetPacing();
            int scale = Mathf.Max(50, RenderScale - scaleReduction);
            DisplayStyle style = Effective(Style);
            if (scene != null && width == displayWidth && height == displayHeight &&
                style == ActiveStyle && PerformanceMode == performanceActive && scale == activeRenderScale) return;
            displayWidth = width;
            displayHeight = height;
            ActiveStyle = style;
            performanceActive = PerformanceMode;
            activeRenderScale = scale;
            presentationMaterial = IsAscii ? asciiMaterial : pixelMaterial;
            float aspect = (float)width / height;
            var size = SceneSize(width, height, style, PerformanceMode, scale, out int block);
            int sceneWidth = size.x, sceneHeight = size.y;
            visible = IsAscii ? Vector2.one : new Vector2((float)width / (sceneWidth * block), (float)height / (sceneHeight * block));
            letterDepth.Clear();
            presentation.Clear();
            ReleaseScene();
            scene = new RenderTexture(sceneWidth, sceneHeight, 24, RenderTextureFormat.ARGB32)
            {
                name = "Gameplay scene color",
                filterMode = IsAscii ? FilterMode.Bilinear : FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            scene.Create();
            sceneCamera.targetTexture = scene;
            sceneCamera.aspect = aspect;
            letterDepth.SetGlobalTexture(DepthId, new RenderTargetIdentifier(scene), RenderTextureSubElement.Depth);
            letterDepth.SetGlobalVector(ViewportId, new Vector4(visible.x, visible.y, (float)height / sceneHeight, 0));
            if (IsAscii)
            {
                glyphGrid = GlyphGrid(width, height, performanceActive);
                SetGlyphGrid(glyphGrid);
                if (cellPassSupported) CreateCellBuffer();
                if (cells != null)
                {
                    presentation.Blit(scene, cells, asciiMaterial, SampleCells);
                    presentation.Blit(cells, BuiltinRenderTextureType.CameraTarget, asciiMaterial, DrawGlyphs);
                }
                else presentation.Blit(scene, BuiltinRenderTextureType.CameraTarget, asciiMaterial, DrawAsciiDirect);
            }
            else
            {
                // Shade once per scene texel, then present with point sampling before the HUD draws.
                pixels = new RenderTexture(sceneWidth, sceneHeight, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Pixel art color",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                pixels.Create();
                // Even without shader support the low-resolution grid stays point sampled.
                if (pixelMaterial != null) presentation.Blit(scene, pixels, pixelMaterial, 0);
                else presentation.Blit(scene, pixels);
                presentation.Blit(pixels, BuiltinRenderTextureType.CameraTarget, visible, Vector2.zero);
            }
        }

        private void CreateCellBuffer()
        {
            cells = new RenderTexture(glyphGrid.x, glyphGrid.y, 0, CellFormat, RenderTextureReadWrite.Linear)
            {
                name = "ASCII glyph indices and colors",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!cells.Create())
            {
                Destroy(cells);
                cells = null;
            }
        }

        private void UpdateEffect()
        {
            if (presentationMaterial == null) return;
            presentationMaterial.SetFloat(ClockId, Time.unscaledTime);
            presentationMaterial.SetFloat(StressId, Stress);
            presentationMaterial.SetFloat(DamageId, Damage);
            presentationMaterial.SetFloat(ColdId, Cold);
            presentationMaterial.SetFloat(MistId, Mist);
            presentationMaterial.SetFloat(FidelityId, Fidelity);
        }

        private void SetGlyphGrid(Vector2Int grid) =>
            asciiMaterial.SetVector(CellsId, new Vector4(grid.x, grid.y, 1f / grid.x, 1f / grid.y));

        internal static Vector2Int GlyphGrid(int width, int height, bool performanceActive)
        {
            int rows = Mathf.Clamp(height / (performanceActive ? 8 : 7), 1, performanceActive ? 84 : 104);
            float cellWidth = (float)height / rows * .63f;
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(width / cellWidth)), rows);
        }

        internal void RenderCapture(RenderTexture target)
        {
            RefreshDisplay(Screen.width, Screen.height);
            float originalAspect = sceneCamera.aspect;
            sceneCamera.aspect = (float)target.width / target.height;
            sceneCamera.Render();
            UpdateEffect();
            Vector2Int captureGrid = IsAscii ? GlyphGrid(target.width, target.height, performanceActive) : Vector2Int.zero;
            if (IsAscii && captureGrid != glyphGrid) SetGlyphGrid(captureGrid);
            if (pixels != null)
            {
                if (pixelMaterial != null) Graphics.Blit(scene, pixels, pixelMaterial, 0);
                else Graphics.Blit(scene, pixels);
                Graphics.Blit(pixels, target, visible, Vector2.zero);
            }
            else if (cells != null)
            {
                bool needsTemporary = captureGrid != glyphGrid;
                RenderTexture cellBuffer = needsTemporary
                    ? RenderTexture.GetTemporary(captureGrid.x, captureGrid.y, 0, CellFormat, RenderTextureReadWrite.Linear)
                    : cells;
                if (needsTemporary)
                {
                    cellBuffer.filterMode = FilterMode.Point;
                    cellBuffer.wrapMode = TextureWrapMode.Clamp;
                }
                Graphics.Blit(scene, cellBuffer, asciiMaterial, SampleCells);
                Graphics.Blit(cellBuffer, target, asciiMaterial, DrawGlyphs);
                if (needsTemporary) RenderTexture.ReleaseTemporary(cellBuffer);
            }
            else Graphics.Blit(scene, target, asciiMaterial, DrawAsciiDirect);
            CaptureLetters(target);
            sceneCamera.aspect = originalAspect;
            if (IsAscii && captureGrid != glyphGrid) SetGlyphGrid(glyphGrid);
        }

        // The settings card uses the same scene budget, postprocess and glyph pitch as gameplay.
        // Render only when the draft changes. Never move the player's camera to compose a preview.
        internal void RenderPreview(Texture sample, RenderTexture target, Vector2Int size, Vector2Int grid)
        {
            var previous = RenderTexture.active;
            RenderTexture source = null, glyphData = null;
            try
            {
                source = RenderTexture.GetTemporary(size.x, size.y, 0, CellFormat);
                source.wrapMode = TextureWrapMode.Clamp;
                source.filterMode = grid.y > 0 ? FilterMode.Bilinear : FilterMode.Point;
                Graphics.Blit(sample, source);
                Material material = grid.y > 0 ? asciiMaterial : pixelMaterial;
                if (material == null) { Graphics.Blit(source, target); return; }
                material.SetFloat(StressId, 0);
                material.SetFloat(MistId, 0);
                material.SetFloat(DamageId, 0);
                material.SetFloat(ColdId, 0);
                if (grid.y == 0) Graphics.Blit(source, target, material, 0);
                else
                {
                    SetGlyphGrid(grid);
                    if (cellPassSupported && (!IsAscii || cells != null))
                    {
                        glyphData = RenderTexture.GetTemporary(grid.x, grid.y, 0, CellFormat, RenderTextureReadWrite.Linear);
                        glyphData.filterMode = FilterMode.Point;
                        glyphData.wrapMode = TextureWrapMode.Clamp;
                        Graphics.Blit(source, glyphData, material, SampleCells);
                        Graphics.Blit(glyphData, target, material, DrawGlyphs);
                    }
                    else Graphics.Blit(source, target, material, DrawAsciiDirect);
                }
            }
            finally
            {
                if (IsAscii) SetGlyphGrid(glyphGrid);
                UpdateEffect();
                RenderTexture.active = previous;
                if (glyphData != null) RenderTexture.ReleaseTemporary(glyphData);
                if (source != null) RenderTexture.ReleaseTemporary(source);
            }
        }

        private void ReleaseScene()
        {
            if (scene != null)
            {
                sceneCamera.targetTexture = null;
                scene.Release();
                Destroy(scene);
                scene = null;
            }
            if (pixels != null)
            {
                pixels.Release();
                Destroy(pixels);
                pixels = null;
            }
            if (cells != null)
            {
                cells.Release();
                Destroy(cells);
                cells = null;
            }
        }

        private void OnDestroy()
        {
            if (presentationCamera != null) presentationCamera.RemoveCommandBuffer(ComposeEvent, presentation);
            if (presentationCamera != null) presentationCamera.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, letterDepth);
            letterDepth.Release();
            presentation?.Release();
            ReleaseScene();
            if (asciiMaterial != null) Destroy(asciiMaterial);
            if (pixelMaterial != null) Destroy(pixelMaterial);
            if (glyphAtlas != null) Destroy(glyphAtlas);
        }
    }
}
