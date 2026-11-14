Shader "VA/Unconscious Button Feedback"
{
    Properties {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Press ("Press", Range(0,1)) = 0
        _Hover ("Hover", Range(0,1)) = 0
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
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            sampler2D _MainTex;
            fixed4 _Color;
            float _Press, _Hover;
            v2f vert(appdata v) {
                v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color*_Color; return o;
            }
            fixed4 frag(v2f i):SV_Target {
                fixed4 c=tex2D(_MainTex,i.uv);
                float2 p=float2(i.uv.x*1672,(1-i.uv.y)*941);
                // Isolate the baked-in button; the title, character and message stay perfectly still.
                float2 lo=float2(520,731), hi=float2(1152,880);
                if (p.x>=lo.x && p.x<=hi.x && p.y>=lo.y && p.y<=hi.y) {
                    float pressed=saturate(_Press);
                    float2 center=(lo+hi)*.5;
                    float2 scale=float2(1-.025*pressed,1-.06*pressed);
                    float2 q=(p-center-float2(0,4*pressed))/scale+center;
                    if (q.x>=lo.x && q.x<=hi.x && q.y>=lo.y && q.y<=hi.y) {
                        c=tex2D(_MainTex,float2(q.x/1672,1-q.y/941));
                    } else {
                        // Reveal a small matching stone strip where the button moves inward.
                        float backgroundX=472+frac((p.x-lo.x)/40)*40;
                        c=tex2D(_MainTex,float2(backgroundX/1672,1-p.y/941));
                    }
                    float face=step(.25,c.r)*step(c.g*1.6,c.r);
                    float letters=step(.55,min(c.r,min(c.g,c.b)));
                    float foreground=max(face,letters);
                    c.rgb*=1+foreground*(.08*saturate(_Hover)-.15*pressed);
                }
                return c*i.color;
            }
            ENDCG
        }
    }
}
