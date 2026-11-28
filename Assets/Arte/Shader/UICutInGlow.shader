Shader "UI/CutInGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Color", Color) = (0.2,1,0.3,1)
        _Pad ("Padding (uv fraction x,y)", Vector) = (0.1,0.1,0,0)
        _OutlinePx ("Outline (px)", Float) = 6
        _GlowPx ("Glow (px)", Float) = 28
        _GlowIntensity ("Glow intensity", Float) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _Pad;
            float _OutlinePx, _GlowPx, _GlowIntensity;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = (v.uv - 0.5) * (1.0 + 2.0 * _Pad.xy) + 0.5;
                o.color = v.color;
                return o;
            }

            float Samp (float2 u)
            {
                float inside = step(0, u.x) * step(u.x, 1) * step(0, u.y) * step(u.y, 1);
                return tex2Dlod(_MainTex, float4(u, 0, 0)).a * inside;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = fwidth(uv);
                float a = Samp(uv);

                float outline = 0;
                float glow = 0;

                [unroll]
                for (int k = 0; k < 16; k++)
                {
                    float ang = k * 0.3926991;
                    float2 dir = float2(cos(ang), sin(ang)) * px;

                    outline = max(outline, Samp(uv + dir * _OutlinePx));
                    outline = max(outline, Samp(uv + dir * _OutlinePx * 0.66));
                    outline = max(outline, Samp(uv + dir * _OutlinePx * 0.33));

                    [unroll]
                    for (int r = 1; r <= 4; r++)
                    {
                        float d = r / 4.0;
                        glow += Samp(uv + dir * (_OutlinePx + _GlowPx * d)) * (1.0 - d);
                    }
                }

                glow = saturate(glow / 24.0 * _GlowIntensity * 2.0);

                float outside = 1.0 - a;
                float o = outline * outside;
                float g = glow * outside;

                float3 rgb = _Color.rgb * (o + g) + o * 0.35;
                float alpha = o * _Color.a;

                fixed4 col = fixed4(rgb * _Color.a, alpha);
                return col * i.color.a;
            }
            ENDCG
        }
    }
}