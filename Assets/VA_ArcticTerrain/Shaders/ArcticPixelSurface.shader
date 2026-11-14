Shader "VA/Arctic Terrain/Pixel Surface"
{
    Properties
    {
        _MainTex ("Pixel Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Brightness ("Surface Brightness", Range(0.35,1.2)) = 1
        _Scroll ("Water Texture Scroll (X,Y)", Vector) = (0,0,0,0)
        _Haze ("Distance Haze", Range(0,1)) = 0.12
        _HazeColor ("Haze Color", Color) = (0.59,0.72,0.82,1)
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
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST,_Color,_Scroll,_HazeColor;
            float _Haze,_Brightness;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; float dist:TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=TRANSFORM_TEX(v.uv,_MainTex)+_Scroll.xy*_Time.y;
                o.color=v.color;
                o.dist=distance(mul(unity_ObjectToWorld,v.vertex).xyz,_WorldSpaceCameraPos);
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float3 color=i.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                color=GammaToLinearSpace(color);
                #endif
                color*=tex2D(_MainTex,i.uv).rgb*_Color.rgb*_Brightness;
                float fog=saturate((i.dist-240)/1250)*_Haze;
                return float4(lerp(color,_HazeColor.rgb,fog),1);
            }
            ENDCG
        }
    }
    Fallback Off
}
