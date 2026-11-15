Shader "RescueHelicopterPS1/PS1 Faceted"
{
    Properties { _MainTex ("Helicopter Atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 normal : NORMAL; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 normal : NORMAL; };
            sampler2D _MainTex;
            float4 _MainTex_ST;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);float shade=0.65+0.35*saturate(dot(UnityObjectToWorldNormal(v.normal),normalize(float3(-0.4,0.8,0.3))));o.color=float4(shade,shade,shade,1);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return fixed4(tex2D(_MainTex,i.uv).rgb*i.color.rgb,1); }
            ENDCG
        }
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="Always" }
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 normal : NORMAL; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 normal : NORMAL; };
            sampler2D _MainTex;
            float4 _MainTex_ST;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);float shade=0.65+0.35*saturate(dot(UnityObjectToWorldNormal(v.normal),normalize(float3(-0.4,0.8,0.3))));o.color=float4(shade,shade,shade,1);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return fixed4(tex2D(_MainTex,i.uv).rgb*i.color.rgb,1); }
            ENDCG
        }
    }
    Fallback Off
}

