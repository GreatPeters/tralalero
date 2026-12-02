Shader "Tralalero/Highway/Guryong bore"
{
    Properties
    {
        [MainTexture] _BaseMap("Finish", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Relief("Facet shading", Range(0,1)) = 0
        _OpenStation("Near roof cutaway, route metres", Float) = -1000
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Relief;
            float _OpenStation;
        CBUFFER_END
        struct Input { float4 pos:POSITION; float3 normal:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; float2 reveal:TEXCOORD1; };
        struct Varying { float4 pos:SV_POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; float2 cutFog:TEXCOORD1; };
        Varying Vert(Input v)
        {
            Varying o;
            o.pos=TransformObjectToHClip(v.pos.xyz);
            float3 n=TransformObjectToWorldNormal(v.normal);
            half diffuse=saturate(dot(n,half3(-.42,.80,-.42)));
            half3 pigment=v.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                pigment=SRGBToLinear(pigment);
            #endif
            o.tint=half4(pigment*_BaseColor.rgb*lerp(1,.57+.43*diffuse,_Relief),1);
            o.uv=v.uv;
            o.cutFog=float2((v.reveal.x-_OpenStation)*.5,ComputeFogFactor(o.pos.z));
            return o;
        }
        void Cut(Varying i)
        {
            // Opaque, depth-writing cutaway. Both passes share the same 2 m transition.
            float threshold=frac(52.9829189*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
            clip(i.cutFog.x-threshold);
        }
        half4 Frag(Varying i):SV_Target
        {
            Cut(i);
            half3 rgb=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*i.tint.rgb;
            return half4(MixFog(rgb,i.cutFog.y),1);
        }
        half4 Depth(Varying i):SV_Target { Cut(i); return 0; }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
    }
}
