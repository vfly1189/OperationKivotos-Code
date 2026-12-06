// 사선 칸에 3D 화면(RenderTexture)을 잘라 넣는 UI 셰이더 — 리더 선택 화면 칸 3개.
//  RawImage의 텍스처(RenderTexture) 색 × 마스크 텍스처(_MaskTex) 알파 = 칸 모양.
//  UGUI Mask(스텐실)는 가장자리가 계단처럼 깨진다 → 마스크 그림의 부드러운 알파를 그대로 써서 사선이 매끈하다.
//  RenderTexture 알파는 안 쓴다 (카메라 출력 알파가 0인 곳이 있어도 칸이 비지 않게).
Shader "Kivotos/UI/MaskedPanel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture (RenderTexture)", 2D) = "white" {}
        _MaskTex ("Mask (알파 = 칸 모양)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f     { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            sampler2D _MaskTex;
            fixed4 _Color;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;   // RawImage.color = 칸 밝기 (고르지 않은 칸은 어둡게)
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 rgb = tex2D(_MainTex, i.uv).rgb;
                fixed mask = tex2D(_MaskTex, i.uv).a;
                return fixed4(rgb * i.color.rgb, mask * i.color.a);
            }
            ENDCG
        }
    }
}
