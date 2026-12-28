// Overcast gothic sky with a moon and two dying suns. Everything is analytic: one draw, no textures except the moon.
Shader "Vampire/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.23, 0.235, 0.26, 1)
        _Zenith ("Zenith", Color) = (0.045, 0.05, 0.075, 1)
        _MoonTex ("Moon", 2D) = "white" {}
        _MoonDir ("Moon direction", Vector) = (-0.35, 0.55, 0.75, 0)
        _MoonSize ("Moon size", Float) = 0.13
        _SunA ("Sun A direction", Vector) = (0.55, 0.22, 0.8, 0)
        _SunB ("Sun B direction", Vector) = (0.72, 0.33, 0.6, 0)
        _SunColorA ("Sun A colour", Color) = (0.95, 0.36, 0.22, 1)
        _SunColorB ("Sun B colour", Color) = (0.85, 0.62, 0.45, 1)
        _SunSizeA ("Sun A size", Float) = 0.07
        _SunSizeB ("Sun B size", Float) = 0.04
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Horizon, _Zenith, _SunColorA, _SunColorB;
            float4 _MoonDir, _SunA, _SunB;
            float _MoonSize, _SunSizeA, _SunSizeB;
            sampler2D _MoonTex;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            float hash (float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
            float vnoise (float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + 1), f.x), f.y);
            }
            float3 sun (float3 d, float3 s, float size, float3 col, float veil)
            {
                float a = acos(clamp(dot(d, normalize(s)), -1, 1));
                float disc = smoothstep(size, size * 0.9, a), halo = exp(-a / (size * 2.2)) * 0.35;
                return col * (disc * lerp(1, 0.45, veil) + halo);
            }
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                float3 c = lerp(_Horizon.rgb, _Zenith.rgb, pow(h, 0.55));
                float2 cp = d.xz / (h + 0.18) * 1.3 + _Time.y * float2(0.006, 0.003);
                float cloud = vnoise(cp) * 0.55 + vnoise(cp * 2.3 + 7) * 0.3 + vnoise(cp * 5.1 + 3) * 0.15;
                float veil = smoothstep(0.38, 0.72, cloud);

                float3 m = normalize(_MoonDir.xyz), r = normalize(cross(float3(0,1,0), m)), u = cross(m, r);
                float2 q = float2(dot(d, r), dot(d, u)) / _MoonSize;
                float facing = step(0, dot(d, m)), rad = length(q);
                fixed4 moon = tex2Dlod(_MoonTex, float4(q * 0.5 + 0.5, 0, 0));
                float inside = facing * step(rad, 1) * moon.a;
                c = lerp(c, moon.rgb * lerp(1, 0.55, veil), inside);
                c += float3(0.55, 0.62, 0.8) * exp(-max(rad - 1, 0) * 1.6) * 0.22 * facing * (1 - inside);
                c += sun(d, _SunA.xyz, _SunSizeA, _SunColorA.rgb, veil) + sun(d, _SunB.xyz, _SunSizeB, _SunColorB.rgb, veil);
                c = lerp(c, _Horizon.rgb * 1.15, veil * 0.45 * smoothstep(0.0, 0.25, h));
                c = lerp(_Horizon.rgb, c, smoothstep(-0.02, 0.10, d.y));
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
