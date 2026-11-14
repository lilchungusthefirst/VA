Shader "VA/Health Frame Black Background"
{
    Properties {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            fixed4 _Color;
            v2f vert(appdata v) {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color * _Color; return o;
            }
            fixed4 frag(v2f i) : SV_Target {
                fixed4 c = tex2D(_MainTex, i.uv);
                // The attached frame PNG has an opaque near-black background.
                // Key only its exterior; preserve the dark cavity and heart outline.
                float2 p = float2(i.uv.x * 2048, (1-i.uv.y)*682);
                bool exterior = p.x < 154 || p.x > 1892 || p.y < 233 || p.y > 434;
                exterior = exterior || (p.x < 275 && p.y < 430 - (p.x-155)*1.62);
                exterior = exterior || (p.x > 635 && p.y < 261);
                exterior = exterior || (p.x > 1790 && p.y > 432 - (p.x-1790)*1.25);
                if (exterior) c.a *= smoothstep(.012, .065, max(c.r,max(c.g,c.b)));
                return c * i.color;
            }
            ENDCG
        }
    }
}
