using System.Numerics;
using Aerolume.Core.Meshes;
using Aerolume.Core.Sim;
using Aerolume.Core.World;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using Metal;
using MetalKit;

namespace Aerolume.iOS.Rendering;

/// <summary>
/// Forward Metal renderer: procedural sky, sun shadow map for the aircraft, lit world with up to 8 real
/// spot lights (landing/taxi lights and apron floods illuminate the ground), and additive light glows.
/// </summary>
sealed class Renderer : MTKViewDelegate
{
    const float NearPlane = 0.25f;
    const int ShadowSize = 2048;

    readonly IMTLDevice device;
    readonly IMTLCommandQueue queue;
    readonly SimSession sim;
    readonly IMTLRenderPipelineState litPipeline, skyPipeline, glowPipeline, shadowPipeline, cloudPipeline;
    readonly IMTLDepthStencilState depthWrite, depthRead, depthOff, shadowDepth;
    readonly IMTLSamplerState repeatSampler, clampSampler;
    readonly IMTLTexture shadowMap, whiteTexture;
    readonly Dictionary<TextureId, IMTLTexture> textures = new();
    readonly List<GpuMesh> worldMeshes = new();
    readonly GpuMesh fuselage, airframe, gear, cockpit;
    readonly IMTLBuffer staticLamps;
    readonly nuint staticLampCount;
    readonly List<Lamp> dynamicLamps = new();
    readonly AircraftModel plane;
    double lastTime;
    float gearPosition = 1;
    float wingFlex;

    GpuModel? importedCockpit;
    readonly DisplayRenderer displays;
    readonly List<GpuMesh> screens = new();
    float selfLitGain = 1;
    public IMTLDevice Device => device;
    public IMTLCommandQueue Queue => queue;
    public void SetCockpit(GpuModel? model)
    {
        importedCockpit = model;
        displays.ClearLive();
        if (model == null) return;
        // Composite the live displays into the cockpit textures that have known display areas.
        var live = new Dictionary<string, IMTLTexture?>();          // by image name (a split variant gets its own copy)
        foreach (var m in model.Meshes)
        {
            m.OriginalTexture ??= m.Texture;
            m.Texture = m.OriginalTexture; m.SelfLit = 0;
            if (m.OriginalTexture == null || string.IsNullOrEmpty(m.ImageName)) continue;
            if (!live.TryGetValue(m.ImageName, out var tex))
                live[m.ImageName] = tex = displays.MakeLive(queue, m.OriginalTexture, m.ImageName);
            if (tex != null) { m.Texture = tex; m.SelfLit = 1; }
        }
    }
    public GpuModel? Cockpit => importedCockpit;

    /// <summary>Last frame's camera and imported-cockpit transforms, for picking cockpit controls.</summary>
    public Matrix4x4 LastInvViewProj, LastCockpitModel;
    public Vector3 LastEye;

    public Action<float>? AfterUpdate;   // called on the main thread each frame with dt
    public bool Paused;

    public Renderer(MTKView view, SimSession sim)
    {
        this.sim = sim;
        device = view.Device!;
        queue = device.CreateCommandQueue()!;

        var library = device.CreateLibrary(Shaders.Source, new MTLCompileOptions(), out NSError? err);
        if (library == null) throw new InvalidOperationException("Shader compile failed: " + err?.LocalizedDescription);

        var vd = new MTLVertexDescriptor();
        vd.Attributes[0].Format = MTLVertexFormat.Float3; vd.Attributes[0].Offset = 0; vd.Attributes[0].BufferIndex = 0;
        vd.Attributes[1].Format = MTLVertexFormat.Float3; vd.Attributes[1].Offset = 12; vd.Attributes[1].BufferIndex = 0;
        vd.Attributes[2].Format = MTLVertexFormat.Float2; vd.Attributes[2].Offset = 24; vd.Attributes[2].BufferIndex = 0;
        vd.Attributes[3].Format = MTLVertexFormat.Float4; vd.Attributes[3].Offset = 32; vd.Attributes[3].BufferIndex = 0;
        vd.Layouts[0].Stride = (nuint)Vertex.Stride;

        IMTLRenderPipelineState Make(string vs, string? fs, bool vertexDescriptor, bool additive, bool depthOnly, bool premultiplied = false)
        {
            var pd = new MTLRenderPipelineDescriptor
            {
                VertexFunction = library.CreateFunction(vs),
                FragmentFunction = fs == null ? null : library.CreateFunction(fs),
                DepthAttachmentPixelFormat = MTLPixelFormat.Depth32Float,
                SampleCount = depthOnly ? 1 : view.SampleCount,
            };
            if (vertexDescriptor) pd.VertexDescriptor = vd;
            if (!depthOnly)
            {
                pd.ColorAttachments[0].PixelFormat = view.ColorPixelFormat;
                if (premultiplied)
                {
                    pd.ColorAttachments[0].BlendingEnabled = true;
                    pd.ColorAttachments[0].SourceRgbBlendFactor = MTLBlendFactor.One;
                    pd.ColorAttachments[0].DestinationRgbBlendFactor = MTLBlendFactor.OneMinusSourceAlpha;
                    pd.ColorAttachments[0].SourceAlphaBlendFactor = MTLBlendFactor.One;
                    pd.ColorAttachments[0].DestinationAlphaBlendFactor = MTLBlendFactor.OneMinusSourceAlpha;
                }
                if (additive)
                {
                    pd.ColorAttachments[0].BlendingEnabled = true;
                    pd.ColorAttachments[0].RgbBlendOperation = MTLBlendOperation.Add;
                    pd.ColorAttachments[0].AlphaBlendOperation = MTLBlendOperation.Add;
                    pd.ColorAttachments[0].SourceRgbBlendFactor = MTLBlendFactor.One;
                    pd.ColorAttachments[0].DestinationRgbBlendFactor = MTLBlendFactor.One;
                    pd.ColorAttachments[0].SourceAlphaBlendFactor = MTLBlendFactor.Zero;
                    pd.ColorAttachments[0].DestinationAlphaBlendFactor = MTLBlendFactor.One;
                }
            }
            var state = device.CreateRenderPipelineState(pd, out NSError? perr);
            if (state == null) throw new InvalidOperationException($"Pipeline {vs}: {perr?.LocalizedDescription}");
            return state;
        }
        litPipeline = Make("vs_lit", "fs_lit", true, false, false);
        skyPipeline = Make("vs_sky", "fs_sky", false, false, false);
        glowPipeline = Make("vs_glow", "fs_glow", false, true, false);
        shadowPipeline = Make("vs_shadow", null, true, false, true);
        cloudPipeline = Make("vs_cloud", "fs_cloud", false, false, false, premultiplied: true);

        // Reverse-Z: larger depth is closer.
        depthWrite = device.CreateDepthStencilState(new MTLDepthStencilDescriptor { DepthCompareFunction = MTLCompareFunction.GreaterEqual, DepthWriteEnabled = true })!;
        depthRead = device.CreateDepthStencilState(new MTLDepthStencilDescriptor { DepthCompareFunction = MTLCompareFunction.GreaterEqual, DepthWriteEnabled = false })!;
        depthOff = device.CreateDepthStencilState(new MTLDepthStencilDescriptor { DepthCompareFunction = MTLCompareFunction.Always, DepthWriteEnabled = false })!;
        shadowDepth = device.CreateDepthStencilState(new MTLDepthStencilDescriptor { DepthCompareFunction = MTLCompareFunction.LessEqual, DepthWriteEnabled = true })!;

        repeatSampler = device.CreateSamplerState(new MTLSamplerDescriptor
        {
            MinFilter = MTLSamplerMinMagFilter.Linear, MagFilter = MTLSamplerMinMagFilter.Linear, MipFilter = MTLSamplerMipFilter.Linear,
            SAddressMode = MTLSamplerAddressMode.Repeat, TAddressMode = MTLSamplerAddressMode.Repeat, MaxAnisotropy = 8,
        })!;
        clampSampler = device.CreateSamplerState(new MTLSamplerDescriptor
        {
            MinFilter = MTLSamplerMinMagFilter.Linear, MagFilter = MTLSamplerMinMagFilter.Linear,
            SAddressMode = MTLSamplerAddressMode.ClampToEdge, TAddressMode = MTLSamplerAddressMode.ClampToEdge,
        })!;

        var sd = MTLTextureDescriptor.CreateTexture2DDescriptor(MTLPixelFormat.Depth32Float, ShadowSize, ShadowSize, false);
        sd.Usage = MTLTextureUsage.RenderTarget | MTLTextureUsage.ShaderRead;
        sd.StorageMode = MTLStorageMode.Private;
        shadowMap = device.CreateTexture(sd)!;

        var white = new Image(4, 4); white.FillRect(0, 0, 4, 4, Vector4.One);
        whiteTexture = TextureLoader.Create(device, queue, white);

        // Geometry and textures
        var world = WorldMeshBuilder.Build();
        foreach (var m in world.Meshes) worldMeshes.Add(GpuMesh.Upload(device, m));
        foreach (var (id, img) in world.Textures) textures[id] = TextureLoader.Create(device, queue, img);
        plane = sim.Aircraft.BuildModel();
        textures[TextureId.Livery] = TextureLoader.Create(device, queue, plane.Livery);
        fuselage = GpuMesh.Upload(device, plane.Fuselage);
        airframe = GpuMesh.Upload(device, plane.Airframe);
        gear = GpuMesh.Upload(device, plane.Gear);
        cockpit = GpuMesh.Upload(device, plane.Cockpit);
        displays = new DisplayRenderer(device, library);
        foreach (var s in plane.CockpitScreens)
        {
            var g = GpuMesh.Upload(device, s);
            g.Texture = displays.Screens[s.Display];
            g.SelfLit = 1;
            screens.Add(g);
        }

        var lamps = sim.AirportLamps.Where(l => l.Kind != LampKind.PapiWhite).Select(ToInstance).ToArray();
        staticLampCount = (nuint)lamps.Length;
        unsafe
        {
            fixed (LampInstance* p = lamps)
                staticLamps = device.CreateBuffer((IntPtr)p, (nuint)(lamps.Length * sizeof(LampInstance)), MTLResourceOptions.StorageModeShared)!;
        }
    }

    static LampInstance ToInstance(Lamp l) => new()
    {
        PosSize = new Vector4(l.Position, l.Size),
        Color = new Vector4(l.Color.X, l.Color.Y, l.Color.Z, l.Kind switch
        {
            LampKind.Approach => 1.6f, LampKind.TaxiCenter => 0.7f, LampKind.Flood => 1.4f, _ => 1.0f,
        }),
    };

    public override void DrawableSizeWillChange(MTKView view, CGSize size) { }

    public override unsafe void Draw(MTKView view)
    {
        double now = CAAnimation.CurrentMediaTime();
        float dt = lastTime == 0 ? 1f / 60 : (float)Math.Clamp(now - lastTime, 0, 0.05);
        lastTime = now;
        if (!Paused) sim.Update(dt);
        AfterUpdate?.Invoke(dt);

        float target = sim.Model.Controls.GearDown ? 1 : 0;
        gearPosition += Math.Clamp(target - gearPosition, -dt / 6, dt / 6);

        var size = view.DrawableSize;
        if (size.Width < 1 || size.Height < 1) return;
        float aspect = (float)(size.Width / size.Height);

        // ---------------- camera and frame uniforms
        var (eye, look, up, fovDeg, interior) = sim.CameraPose();
        var viewM = Matrix4x4.CreateLookAt(eye, look, up);
        float f = 1 / MathF.Tan(fovDeg * M.Deg / 2);
        var proj = new Matrix4x4(f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, 0, -1, 0, 0, NearPlane, 0);   // infinite reverse-Z
        var viewProj = viewM * proj;
        Matrix4x4.Invert(viewProj, out var invViewProj);
        LastInvViewProj = invViewProj; LastEye = eye;

        var light = sim.CurrentLighting();
        var aircraftPos = sim.Model.Position;
        var shadowUp = MathF.Abs(light.SunDir.Y) > 0.95f ? Vector3.UnitX : Vector3.UnitY;
        var lightView = Matrix4x4.CreateLookAt(aircraftPos + light.SunDir * 220, aircraftPos, shadowUp);
        float ext = sim.Aircraft.ShadowExtent;
        var shadowViewProj = lightView * Matrix4x4.CreateOrthographic(ext, ext, 1, 500);
        if (interior)
        {
            // cockpit view: a tight shadow frustum around the flight deck (≈3 mm texels) so the glareshield,
            // window frames and knobs cast proper shadows and sunlight comes in through the windows
            var lv = Matrix4x4.CreateLookAt(eye + light.SunDir * 15, eye, shadowUp);
            shadowViewProj = lv * Matrix4x4.CreateOrthographic(7, 7, 1, 30);
        }

        var fu = new FrameUniforms
        {
            ViewProj = viewProj, InvViewProj = invViewProj, ShadowViewProj = shadowViewProj,
            CameraPos = new Vector4(eye, (float)(sim.Clock % 10000)),
            CameraRight = new Vector4(viewM.M11, viewM.M21, viewM.M31, 0),
            CameraUp = new Vector4(viewM.M12, viewM.M22, viewM.M32, 0),
            SunDir = new Vector4(light.SunDir, light.SunIntensity),
            SunColor = new Vector4(light.SunColor, 1),
            SkyAmbient = new Vector4(light.SkyAmbient, 1), GroundAmbient = new Vector4(light.GroundAmbient, 1),
            FogColor = new Vector4(light.Horizon * 0.92f, light.FogDensity),
            HorizonColor = new Vector4(light.Horizon, 1), ZenithColor = new Vector4(light.Zenith, 1),
            Clouds = new Vector4(light.CloudBase, light.CloudCover, 300, (float)(sim.Clock * 0.0025 % 1000)),
            Cabin = new Vector4(sim.Model.Orientation.Forward(), 2.2f),
        };
        var spots = sim.SpotLights(eye);
        int n = Math.Min(spots.Count, 8);
        for (int i = 0; i < n; i++)
        {
            var s = spots[i];
            fu.SpotPos[i * 4] = s.Position.X; fu.SpotPos[i * 4 + 1] = s.Position.Y; fu.SpotPos[i * 4 + 2] = s.Position.Z; fu.SpotPos[i * 4 + 3] = s.Range;
            fu.SpotDir[i * 4] = s.Direction.X; fu.SpotDir[i * 4 + 1] = s.Direction.Y; fu.SpotDir[i * 4 + 2] = s.Direction.Z; fu.SpotDir[i * 4 + 3] = s.CosOuter;
            fu.SpotColor[i * 4] = s.Color.X; fu.SpotColor[i * 4 + 1] = s.Color.Y; fu.SpotColor[i * 4 + 2] = s.Color.Z; fu.SpotColor[i * 4 + 3] = s.CosInner;
        }
        float exposure = light.Exposure * (interior ? 1.9f : 1f);      // the eye adapts to the darker flight deck
        fu.Params = new Vector4((float)(sim.Clock % 1000), exposure, light.Night, n);

        var aircraftM = sim.AircraftMatrix;
        var gearM = Matrix4x4.CreateTranslation(0, (1 - gearPosition) * sim.Aircraft.GearRetractLift, 0) * aircraftM;
        var tm = sim.Model.Telemetry;
        float flexPerG = plane.WingTipX * 0.07f;
        float flexTarget = tm.OnGround ? flexPerG * 0.15f : flexPerG * Math.Clamp(tm.GLoad, -0.5f, 2.5f);
        wingFlex += (flexTarget - wingFlex) * Math.Clamp(dt * 3, 0, 1);
        bool showGear = gearPosition > 0.05f;

        var cb = queue.CommandBuffer()!;
        selfLitGain = 0.9f / MathF.Max(exposure, 0.05f);
        if (interior) displays.Encode(cb, sim, dt, builtInScreens: importedCockpit == null);

        // ---------------- shadow pass (aircraft only, daytime/dusk)
        bool shadows = light.SunDir.Y > 0.03f && light.Night < 0.9f;
        {
            var sp = MTLRenderPassDescriptor.CreateRenderPassDescriptor();
            sp.DepthAttachment.Texture = shadowMap;
            sp.DepthAttachment.LoadAction = MTLLoadAction.Clear;
            sp.DepthAttachment.StoreAction = MTLStoreAction.Store;
            sp.DepthAttachment.ClearDepth = 1.0;
            var se = cb.CreateRenderCommandEncoder(sp)!;
            if (shadows)
            {
                se.SetRenderPipelineState(shadowPipeline);
                se.SetDepthStencilState(shadowDepth);
                se.SetCullMode(MTLCullMode.None);
                se.SetVertexBytes((IntPtr)(&fu), (nuint)sizeof(FrameUniforms), 1);
                if (interior)
                {
                    if (importedCockpit != null) foreach (var m in importedCockpit.Meshes) DrawMesh(se, m, CockpitMatrix(aircraftM), false);
                    else DrawMesh(se, cockpit, aircraftM, false);
                }
                else
                {
                    DrawMesh(se, fuselage, aircraftM, false);
                    DrawMesh(se, airframe, aircraftM, false, wingFlex);
                    if (showGear) DrawMesh(se, gear, gearM, false);
                }
            }
            se.EndEncoding();
        }

        // ---------------- main pass
        var rpd = view.CurrentRenderPassDescriptor;
        var drawable = view.CurrentDrawable;
        if (rpd == null || drawable == null) { cb.Commit(); return; }
        var enc = cb.CreateRenderCommandEncoder(rpd)!;
        enc.SetCullMode(MTLCullMode.None);
        enc.SetVertexBytes((IntPtr)(&fu), (nuint)sizeof(FrameUniforms), 1);
        enc.SetFragmentBytes((IntPtr)(&fu), (nuint)sizeof(FrameUniforms), 1);

        enc.SetRenderPipelineState(skyPipeline);
        enc.SetDepthStencilState(depthOff);
        enc.DrawPrimitives(MTLPrimitiveType.Triangle, 0, 3);

        enc.SetRenderPipelineState(litPipeline);
        enc.SetDepthStencilState(depthWrite);
        enc.SetFragmentTexture(shadowMap, 1);
        enc.SetFragmentSamplerState(repeatSampler, 0);
        enc.SetFragmentSamplerState(clampSampler, 1);
        foreach (var m in worldMeshes) DrawMesh(enc, m, Matrix4x4.Identity, shadows);
        if (!interior) DrawMesh(enc, fuselage, aircraftM, shadows);
        DrawMesh(enc, airframe, aircraftM, shadows, wingFlex);
        if (showGear && !interior) DrawMesh(enc, gear, gearM, shadows);
        if (interior)
        {
            if (importedCockpit != null)
            {
                var cockpitM = CockpitMatrix(aircraftM);
                LastCockpitModel = cockpitM;
                foreach (var m in importedCockpit.Meshes) DrawMesh(enc, m, cockpitM, shadows, interior: true);
            }
            else
            {
                DrawMesh(enc, cockpit, aircraftM, shadows, interior: true);
                foreach (var s in screens) DrawMesh(enc, s, aircraftM, false, interior: true);
            }
        }

        // cloud layer (premultiplied alpha, depth-tested against terrain and aircraft)
        if (light.CloudCover > 0.01f)
        {
            enc.SetRenderPipelineState(cloudPipeline);
            enc.SetDepthStencilState(depthRead);
            enc.DrawPrimitives(MTLPrimitiveType.TriangleStrip, 0, 4);
        }

        // light glows
        sim.DynamicLamps(dynamicLamps);
        enc.SetRenderPipelineState(glowPipeline);
        enc.SetDepthStencilState(depthRead);
        enc.SetVertexBuffer(staticLamps, 0, 0);
        enc.DrawPrimitives(MTLPrimitiveType.TriangleStrip, 0, 4, staticLampCount);
        int dynCount = Math.Min(dynamicLamps.Count, 96);
        if (dynCount > 0)
        {
            var inst = stackalloc LampInstance[dynCount];
            for (int i = 0; i < dynCount; i++) inst[i] = ToInstance(dynamicLamps[i]);
            enc.SetVertexBytes((IntPtr)inst, (nuint)(dynCount * sizeof(LampInstance)), 0);
            enc.DrawPrimitives(MTLPrimitiveType.TriangleStrip, 0, 4, (nuint)dynCount);
        }

        enc.EndEncoding();
        cb.PresentDrawable(drawable);
        cb.Commit();
    }

    Matrix4x4 CockpitMatrix(Matrix4x4 aircraftM)
    {
        var a = sim.Aircraft;
        return Matrix4x4.CreateTranslation(-a.CockpitModelEye) * Matrix4x4.CreateScale(a.CockpitModelScale)
               * Matrix4x4.CreateTranslation(a.CockpitEye) * aircraftM;
    }

    unsafe void DrawMesh(IMTLRenderCommandEncoder enc, GpuMesh mesh, Matrix4x4 model, bool receiveShadow, float flex = 0, bool interior = false)
    {
        var src = mesh.Source;
        var ou = new ObjectUniforms
        {
            Model = model,
            Tint = Vector4.One,
            Emissive = new Vector4(src.Emissive, mesh.SelfLit * selfLitGain),
            Material = new Vector4(src.Specular, Math.Clamp(MathF.Log2(MathF.Max(src.Shininess, 1)) / 7f, 0, 0.95f), src.Texture == TextureId.None && mesh.Texture == null ? 0 : 1, receiveShadow ? 1 : 0),
            Extra = new Vector4(flex, plane.WingRootX, plane.WingTipX, interior ? 2 : src.Name == "terrain" ? 1 : 0),
        };
        enc.SetVertexBytes((IntPtr)(&ou), (nuint)sizeof(ObjectUniforms), 2);
        enc.SetFragmentBytes((IntPtr)(&ou), (nuint)sizeof(ObjectUniforms), 2);
        IMTLTexture tex = mesh.Texture ?? (src.Texture != TextureId.None && textures.TryGetValue(src.Texture, out var t) ? t : whiteTexture);
        enc.SetFragmentTexture(tex, 0);
        enc.SetVertexBuffer(mesh.Vertices, 0, 0);
        enc.DrawIndexedPrimitives(MTLPrimitiveType.Triangle, mesh.IndexCount, MTLIndexType.UInt32, mesh.Indices, 0);
    }
}
