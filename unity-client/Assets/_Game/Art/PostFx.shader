Shader "Lunhui/PostFx"
{
    Properties
    {
        [HideInInspector] _MainTex ("Source", 2D) = "white" {}
        [HideInInspector] _BloomTex ("Bloom", 2D) = "black" {}
        _Threshold ("Bloom threshold", Float) = 0.72
        _SoftKnee ("Bloom knee width", Float) = 0.18
        _BlurDir ("Blur direction in texels", Vector) = (1,0,0,0)
        _BloomIntensity ("Bloom intensity", Range(0,2)) = 0.55
        _BloomTint ("Bloom tint", Vector) = (1,0.86,0.7,1)
        _Saturation ("Saturation", Range(0,2)) = 1.12
        _Contrast ("Contrast", Range(0,2)) = 1.06
        _WarmTint ("Day color multiplier", Vector) = (1.018,1.002,0.984,1)
        _NightTint ("Night factor", Range(0,1)) = 0
        _Vignette ("Vignette strength", Range(0,1)) = 0.22
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        sampler2D _BloomTex;
        float4 _MainTex_TexelSize;
        float4 _BlurDir;
        half _Threshold, _SoftKnee, _BloomIntensity;
        half _Saturation, _Contrast, _NightTint, _Vignette;
        half4 _BloomTint, _WarmTint;

        // Store bloom in a consistent orientation when the camera input is an MSAA resolve.
        float2 BloomUV(float2 uv)
        {
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0.0) uv.y = 1.0 - uv.y;
            #endif
            return uv;
        }

        half4 Prefilter(v2f_img i) : SV_Target
        {
            float2 uv = BloomUV(i.uv);
            float2 d = abs(_MainTex_TexelSize.xy) * 0.5;
            half3 c = tex2D(_MainTex, uv + float2(-d.x, -d.y)).rgb;
            c += tex2D(_MainTex, uv + float2(d.x, -d.y)).rgb;
            c += tex2D(_MainTex, uv + float2(-d.x, d.y)).rgb;
            c += tex2D(_MainTex, uv + d).rgb;
            c *= 0.25h;
            half brightness = max(c.r, max(c.g, c.b));
            half knee = max(_SoftKnee, 0.0001h);
            half shoulder = clamp(brightness - _Threshold + knee, 0.0h, 2.0h * knee);
            shoulder = shoulder * shoulder / (4.0h * knee);
            half weight = max(shoulder, brightness - _Threshold) / max(brightness, 0.0001h);
            return half4(c * weight, 1.0h);
        }

        half4 Blur(v2f_img i) : SV_Target
        {
            float2 uv = i.uv;
            float2 d = abs(_MainTex_TexelSize.xy) * _BlurDir.xy;
            half3 c = tex2D(_MainTex, uv).rgb * 0.22702703h;
            c += (tex2D(_MainTex, uv - d).rgb + tex2D(_MainTex, uv + d).rgb) * 0.19459459h;
            c += (tex2D(_MainTex, uv - 2.0*d).rgb + tex2D(_MainTex, uv + 2.0*d).rgb) * 0.12162162h;
            c += (tex2D(_MainTex, uv - 3.0*d).rgb + tex2D(_MainTex, uv + 3.0*d).rgb) * 0.05405405h;
            c += (tex2D(_MainTex, uv - 4.0*d).rgb + tex2D(_MainTex, uv + 4.0*d).rgb) * 0.01621622h;
            return half4(c, 1.0h);
        }

        half4 Composite(v2f_img i) : SV_Target
        {
            half4 source = tex2D(_MainTex, i.uv);
            half3 bloom = tex2D(_BloomTex, BloomUV(i.uv)).rgb;
            half3 c = source.rgb + bloom * (_BloomIntensity * _BloomTint.rgb);
            half luma = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
            c = lerp(luma.xxx, c, _Saturation);
            #ifdef UNITY_COLORSPACE_GAMMA
            const half pivot = 0.46h;
            #else
            const half pivot = 0.18h;
            #endif
            c = (c - pivot) * _Contrast + pivot;
            c *= lerp(_WarmTint.rgb, half3(0.978h, 0.962h, 1.055h), saturate(_NightTint));
            float2 edge = abs(2.0 * i.uv - 1.0);
            float rim = smoothstep(0.32, 1.0, 1.0 - (1.0-edge.x*edge.x)*(1.0-edge.y*edge.y));
            c *= 1.0h - _Vignette * rim;
            return half4(max(c, 0.0h), source.a);
        }
        ENDCG

        Pass
        {
            Name "Prefilter"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Prefilter
            ENDCG
        }
        Pass
        {
            Name "Blur"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Blur
            ENDCG
        }
        Pass
        {
            Name "Composite"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Composite
            ENDCG
        }
    }
    Fallback Off
}
