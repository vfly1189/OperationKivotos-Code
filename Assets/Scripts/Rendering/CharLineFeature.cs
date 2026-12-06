using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// 화면 공간 안쪽 선 — 반전 메시 외곽선이 못 긋는 "붙어 있는 부위" 안쪽 선을 긋는다.
//  반전 메시는 깊이 차이가 있는 실루엣에서만 선이 생겨서, 허벅지끼리처럼 맞닿은 곳은 비어 있다.
//  1) CharToon의 CharLineNormals 패스가 있는 물체(= 캐릭터만)를 따로 그려 노멀 · 깊이 버퍼를 만든다
//  2) 후처리 직전에 화면 전체를 한 번 돌며 노멀이 꺾이거나 깊이가 튀는 곳의 화면 색을 어둡게 곱한다
//  렌더러(PC_Renderer)에 붙으므로 게임 카메라 · EX 컷인 카메라 모두 적용된다. 값은 LookSettings(LookRig)에서 조절.
public class CharLineFeature : ScriptableRendererFeature
{
    [SerializeField] Shader _compositeShader;   // Hidden/OperationKivotos/CharLineComposite

    Material _material;
    CharLinePass _pass;

    // 패스 하나 만들기 (렌더러가 처음 만들 때 한 번)
    public override void Create()
    {
        // 후처리 직전 — 뒤에 오는 SMAA가 이 선까지 부드럽게 만든다
        _pass = new CharLinePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
    }

    // 카메라마다 매 프레임 — 프리뷰 · 반사 카메라는 건너뛴다
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_compositeShader == null) return;
        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType == CameraType.Preview || cameraType == CameraType.Reflection) return;

        if (_material == null) _material = CoreUtils.CreateEngineMaterial(_compositeShader);
        _pass.Setup(_material);
        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_material);
        _material = null;
    }

    class CharLinePass : ScriptableRenderPass
    {
        static readonly ShaderTagId LineNormalsTag = new ShaderTagId("CharLineNormals");
        static readonly int CharLineTexId = Shader.PropertyToID("_CharLineTex");
        static readonly int SceneDepthTexId = Shader.PropertyToID("_SceneDepthTex");
        static readonly int CharLineSizeId = Shader.PropertyToID("_CharLineSize");

        Material _material;

        class DrawData
        {
            public RendererListHandle RendererList;
        }

        class CompositeData
        {
            public Material Material;
            public TextureHandle CharLineTex;
            public TextureHandle SceneDepthTex;
            public Vector4 Size;
        }

        public void Setup(Material material)
        {
            _material = material;
            // 가려짐 판정에 카메라 깊이 텍스처가 필요하다
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        // 1) 캐릭터만 노멀 · 깊이 버퍼에 그리기 → 2) 화면 색 위에 안쪽 선 곱하기
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();

            if (resourceData.isActiveTargetBackBuffer || !resourceData.cameraDepthTexture.IsValid()) return;

            // 캐릭터 버퍼: 노멀(옥타) · 가중치 · 뷰 깊이 → 부호 있는 실수가 필요해서 RGBA16F, MSAA 없이
            RenderTextureDescriptor colorDesc = cameraData.cameraTargetDescriptor;
            colorDesc.msaaSamples = 1;
            colorDesc.depthStencilFormat = GraphicsFormat.None;
            colorDesc.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
            TextureHandle charLineTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, colorDesc, "_CharLineTex", true);

            RenderTextureDescriptor depthDesc = cameraData.cameraTargetDescriptor;
            depthDesc.msaaSamples = 1;
            depthDesc.graphicsFormat = GraphicsFormat.None;
            depthDesc.depthStencilFormat = GraphicsFormat.D32_SFloat;
            TextureHandle charLineDepth = UniversalRenderer.CreateRenderGraphTexture(renderGraph, depthDesc, "_CharLineDepth", true);

            // 1) CharLineNormals 패스가 있는 물체만 그린다
            using (var builder = renderGraph.AddRasterRenderPass<DrawData>("CharLine Normals", out DrawData drawData))
            {
                DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
                    LineNormalsTag, renderingData, cameraData, lightData, cameraData.defaultOpaqueSortFlags);
                var rendererListParams = new RendererListParams(
                    renderingData.cullResults, drawingSettings, new FilteringSettings(RenderQueueRange.opaque));
                drawData.RendererList = renderGraph.CreateRendererList(rendererListParams);

                builder.UseRendererList(drawData.RendererList);
                builder.SetRenderAttachment(charLineTex, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(charLineDepth, AccessFlags.Write);
                builder.SetRenderFunc((DrawData data, RasterGraphContext context) =>
                {
                    context.cmd.DrawRendererList(data.RendererList);
                });
            }

            // 2) 화면 색 위에 안쪽 선을 곱한다
            using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("CharLine Composite", out CompositeData compositeData))
            {
                compositeData.Material = _material;
                compositeData.CharLineTex = charLineTex;
                compositeData.SceneDepthTex = resourceData.cameraDepthTexture;
                compositeData.Size = new Vector4(colorDesc.width, colorDesc.height, 0f, 0f);

                builder.UseTexture(charLineTex, AccessFlags.Read);
                builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc((CompositeData data, RasterGraphContext context) =>
                {
                    data.Material.SetTexture(CharLineTexId, data.CharLineTex);
                    data.Material.SetTexture(SceneDepthTexId, data.SceneDepthTex);
                    data.Material.SetVector(CharLineSizeId, data.Size);
                    Blitter.BlitTexture(context.cmd, new Vector4(1f, 1f, 0f, 0f), data.Material, 0);
                });
            }
        }
    }
}
