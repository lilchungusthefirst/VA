Shader "VA/Arctic Forest/Instanced Matte Pixel"
{
    Properties
    {
        _MainTex ("Pixel Texture", 2D) = "white" {}
        _Tint ("Original Material Colour", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = .35
        _Cull ("Cull", Float) = 2
        _DrawDistance ("Draw Distance", Float) = 1200
        _FadeWidth ("Distance Fade", Float) = 100
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            // Omit LightMode: Built-in uses Always; URP uses SRPDefaultUnlit.
            Cull [_Cull] ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Tint;
            float _Cutoff, _DrawDistance, _FadeWidth;
            struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 shade:TEXCOORD1; float dist:TEXCOORD2; };
            v2f vert(appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=TRANSFORM_TEX(v.uv,_MainTex);
                float3 n=normalize(UnityObjectToWorldNormal(v.normal));
                float light=saturate(dot(n,normalize(float3(-.75,.30,-.55)))*.88+.20);
                o.shade=lerp(float3(.40,.52,.69),float3(1,1,.97),light);
                o.dist=distance(mul(unity_ObjectToWorld,v.vertex).xyz,_WorldSpaceCameraPos);return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 tex=tex2D(_MainTex,i.uv)*_Tint;clip(tex.a-_Cutoff);
                float fade=saturate((_DrawDistance-i.dist)/max(1,_FadeWidth));
                float2 pixel=floor(i.pos.xy);
                float threshold=frac(52.9829189*frac(dot(pixel,float2(.06711056,.00583715))));
                clip(fade-threshold-.001);
                float3 shade=i.shade;
                #ifndef UNITY_COLORSPACE_GAMMA
                shade=GammaToLinearSpace(shade);
                #endif
                float3 colour=tex.rgb*shade;
                return float4(lerp(colour,float3(.59,.72,.82),saturate((i.dist-3000)/27000)*.3),1);
            }
            ENDCG
        }
    }
    Fallback Off
}
