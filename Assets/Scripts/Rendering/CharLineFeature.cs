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
    [SerializeField] private Shader _compositeShader;   // Hidden/OperationKivotos/CharLineComposite

    private Material _material;
    private CharLinePass _pass;

    public override void Create()
    {
        // 후처리 직전 — 뒤에 오는 SMAA가 이 선까지 부드럽게 만든다
        _pass = new CharLinePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
    }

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

    private class CharLinePass : ScriptableRenderPass
    {
        private static readonly ShaderTagId _lineNormalsTag = new ShaderTagId("CharLineNormals");
        private static readonly int _charLineTexId = Shader.PropertyToID("_CharLineTex");
        private static readonly int _sceneDepthTexId = Shader.PropertyToID("_SceneDepthTex");
        private static readonly int _charLineSizeId = Shader.PropertyToID("_CharLineSize");

        private Material _material;

        private class DrawData
        {
            public RendererListHandle rendererList;
        }

        private class CompositeData
        {
            public Material material;
            public TextureHandle charLineTex;
            public TextureHandle sceneDepthTex;
            public Vector4 size;
        }

        public void Setup(Material material)
        {
            _material = material;
            // 가려짐 판정에 카메라 깊이 텍스처가 필요하다
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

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
                    _lineNormalsTag, renderingData, cameraData, lightData, cameraData.defaultOpaqueSortFlags);
                var rendererListParams = new RendererListParams(
                    renderingData.cullResults, drawingSettings, new FilteringSettings(RenderQueueRange.opaque));
                drawData.rendererList = renderGraph.CreateRendererList(rendererListParams);

                builder.UseRendererList(drawData.rendererList);
                builder.SetRenderAttachment(charLineTex, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(charLineDepth, AccessFlags.Write);
                builder.SetRenderFunc((DrawData data, RasterGraphContext context) =>
                {
                    context.cmd.DrawRendererList(data.rendererList);
                });
            }

            // 2) 화면 색 위에 안쪽 선을 곱한다
            using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("CharLine Composite", out CompositeData compositeData))
            {
                compositeData.material = _material;
                compositeData.charLineTex = charLineTex;
                compositeData.sceneDepthTex = resourceData.cameraDepthTexture;
                compositeData.size = new Vector4(colorDesc.width, colorDesc.height, 0f, 0f);

                builder.UseTexture(charLineTex, AccessFlags.Read);
                builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc((CompositeData data, RasterGraphContext context) =>
                {
                    data.material.SetTexture(_charLineTexId, data.charLineTex);
                    data.material.SetTexture(_sceneDepthTexId, data.sceneDepthTex);
                    data.material.SetVector(_charLineSizeId, data.size);
                    Blitter.BlitTexture(context.cmd, new Vector4(1f, 1f, 0f, 0f), data.material, 0);
                });
            }
        }
    }
}
