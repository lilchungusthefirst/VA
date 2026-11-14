Shader "VA/Arctic World 30/Matte Pixel"
{
    Properties
    {
        _MainTex ("Pixel Texture", 2D) = "white" {}
        _AtlasRect ("Texture Region (UV start, size)", Vector) = (0,0,1,1)
        _Brightness ("Brightness", Range(0.35,1.2)) = 1
        _Scroll ("Water Scroll", Vector) = (0,0,0,0)
        _Haze ("Distant Haze", Range(0,1)) = 0.3
        _HazeColor ("Haze Colour", Color) = (0.59,0.72,0.82,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _Scroll, _HazeColor, _AtlasRect;
            float _Brightness, _Haze;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; float dist:TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o; o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=TRANSFORM_TEX(v.uv,_MainTex)+_Scroll.xy*_Time.y;
                o.color=v.color;
                o.dist=distance(mul(unity_ObjectToWorld,v.vertex).xyz,_WorldSpaceCameraPos);
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float3 c=i.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                c=GammaToLinearSpace(c);
                #endif
                float2 sampleUV=frac(i.uv)*_AtlasRect.zw+_AtlasRect.xy;
                c*=tex2Dgrad(_MainTex,sampleUV,ddx(i.uv)*_AtlasRect.zw,ddy(i.uv)*_AtlasRect.zw).rgb*_Brightness;
                return float4(lerp(c,_HazeColor.rgb,saturate((i.dist-3000)/27000)*_Haze),1);
            }
            ENDCG
        }
    }
    Fallback Off
}
