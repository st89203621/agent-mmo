Shader "Lunhui/GuofengDoubleSided"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RimColor ("Rim Color", Color) = (0.87, 0.96, 0.96, 1)
        _RimIntensity ("Rim Intensity", Float) = 0.35
        _SssColor ("Skin SSS Color", Color) = (0.96, 0.72, 0.66, 1)
        _SssStrength ("Skin SSS Strength", Float) = 0.15
        _FaceSharpen ("Face Sharpen", Range(0, 1)) = 0.65
        _GauzeFade ("Gauze Edge Dither", Range(0, 1)) = 0.0
        _MoveSpeed ("Move Speed", Float) = 0
        _TrailDir ("Trail Dir", Vector) = (0, 0, 0, 0)
        _CullMode ("Cull Mode", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        // 手写 ForwardBase：弃用 Surface Shader —— 其自动生成的 v2f_surf.worldNormal
        // 在移动端被强制 mediump，退化三角形/蒙皮产生 NaN 后 GLES/Vulkan 的 clamp(NaN)
        // 输出纯白（D3D11 的 saturate(NaN)=0 吞掉），呈沿三角形边的 1px 白色锯齿线。
        // 本 Pass 全链路 float + centroid 插值 + SafeNormalize + 输出 saturate。
        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            Cull [_CullMode]
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float4 _RimColor;
            float _RimIntensity;
            float4 _SssColor;
            float _SssStrength;
            float _FaceSharpen;
            float _GauzeFade;
            float _MoveSpeed;
            float4 _TrailDir;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos         : SV_POSITION;
                centroid float2 uv : TEXCOORD0;
                centroid float3 worldPos    : TEXCOORD1;
                centroid float3 worldNormal : TEXCOORD2;
                centroid float4 vColor      : TEXCOORD3;
            };

            inline float3 SafeNormalize(float3 v, float3 fallback)
            {
                float lenSq = dot(v, v);
                return (lenSq > 1e-8) ? (v * rsqrt(lenSq)) : fallback;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = mul(v.normal, (float3x3)unity_WorldToObject);
                o.worldNormal = SafeNormalize(wn, float3(0, 1, 0));
                o.vColor = v.color;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 ddxUV = ddx(uv);
                float2 ddyUV = ddy(uv);
                float4 tex = tex2D(_MainTex, uv) * _Color;

                float faceMask = saturate(i.vColor.r);
                float gauze = saturate(i.vColor.a);
                float ao = lerp(1.0, saturate(i.vColor.b), 0.25);

                // 面部 5-tap 限幅锐化
                float camDist = length(_WorldSpaceCameraPos.xyz - i.worldPos);
                float sharpWeight = faceMask * _FaceSharpen * saturate((3.2 - camDist) / 1.8);
                if (sharpWeight > 0.01)
                {
                    float2 ts = _MainTex_TexelSize.xy * 0.85;
                    float3 n0 = tex2Dgrad(_MainTex, uv + float2( ts.x, 0.0), ddxUV, ddyUV).rgb;
                    float3 n1 = tex2Dgrad(_MainTex, uv + float2(-ts.x, 0.0), ddxUV, ddyUV).rgb;
                    float3 n2 = tex2Dgrad(_MainTex, uv + float2(0.0,  ts.y), ddxUV, ddyUV).rgb;
                    float3 n3 = tex2Dgrad(_MainTex, uv + float2(0.0, -ts.y), ddxUV, ddyUV).rgb;
                    float3 avg = (n0 + n1 + n2 + n3) * 0.25 * _Color.rgb;
                    float3 detail = clamp(tex.rgb - avg, -0.18, 0.18);
                    tex.rgb = saturate(tex.rgb + detail * sharpWeight);
                }

                float3 n = SafeNormalize(i.worldNormal, float3(0, 1, 0));
                float3 V = SafeNormalize(_WorldSpaceCameraPos.xyz - i.worldPos, float3(0, 0, 1));
                // 双面法线统一朝向观察者：Cull Off 下裙内层/开洞处的背面（或法线朝内
                // 的衬面）若按原法线参与光照会整片发黑，呈"破洞/裂纹"状暗斑
                // （Debug2 纯贴图下消失=纯着色问题）。翻转后两面按同一亮度着色。
                if (dot(n, V) < 0) n = -n;
                float3 L = float3(0.220022, 0.600060, 0.770077);

                float ndl = saturate(dot(n, L) * 0.5 + 0.5);
                ndl = lerp(ndl, 0.55 + 0.45 * ndl, gauze * 0.45);
                const float Amb = 0.52;
                float3 col = tex.rgb * (Amb + (1.0 - Amb) * ndl) * ao;

                // 隔离面部高光分支，彻底避免 lerp(col, NaN, 0.0) 污染
                if (faceMask > 0.001)
                {
                    float wrapped = saturate((dot(n, L) + 0.4) / 1.4);
                    float3 skin = tex.rgb * (Amb + (1.0 - Amb) * wrapped) * ao;
                    float3 H = SafeNormalize(L + V, n);
                    float ndh = saturate(dot(n, H));
                    skin += pow(max(ndh, 1e-4), 18.0) * 0.08;
                    col = lerp(col, skin, faceMask);
                }

                return float4(saturate(col), 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
