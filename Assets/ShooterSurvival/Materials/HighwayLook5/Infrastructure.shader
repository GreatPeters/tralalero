Shader "Tralalero/Highway/Look 5 Infrastructure"
{
 Properties
 {
  _BaseColor("Surface",Color)=(0.35,0.4,0.42,1)
  _Style("Panel mode",Float)=0
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   Name "Forward"
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor;
   float _Style;
   CBUFFER_END

   struct Attributes { float4 positionOS : POSITION; half3 normalOS : NORMAL; float3 panelYZ : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Varyings
   {
    float4 positionCS : SV_POSITION;
    float3 world : TEXCOORD0;
    float3 local : TEXCOORD1;
    half3 normal : TEXCOORD2;
    half fog : TEXCOORD3;
    UNITY_VERTEX_OUTPUT_STEREO
   };
   Varyings Vert(Attributes v)
   {
    Varyings o=(Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.local=v.positionOS.xyz;
    // Joined acoustic panels retain the original cube's procedural UV domain.
    if (v.panelYZ.z == 1) o.local.yz=v.panelYZ.xy;
    o.world=TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(v.normalOS);
    o.fog=ComputeFogFactor(o.positionCS.z);
    return o;
   }
   float Noise(float2 p) {return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   half4 Frag(Varyings i) : SV_Target
   {
    half3 n=normalize(i.normal);
    half3 c=_BaseColor.rgb;
    if(_Style==1)
    {
     float u=(i.local.z+.5)*5.0, y=saturate(i.local.y+.5);
     float edge=min(frac(u),1-frac(u));
     half seam=1-smoothstep(.012,.027,edge);
     half3 pane=lerp(c*.76,c*1.20,smoothstep(.31,.99,y));
     pane*=lerp(.90,1.09,Noise(float2(floor(u),15)));
     float2 perforation=float2(u*22,y*96);
     half anti=1-smoothstep(.04,.20,max(fwidth(perforation.x),fwidth(perforation.y)));
     half dotShade=(1-smoothstep(.11,.31,length(frac(perforation)-.5)))*anti;
     pane*=1-dotShade*.11;
     half3 plinth=half3(.240,.229,.204)*lerp(.69,1.07,smoothstep(.00,.27,y));
     c=lerp(plinth,pane,smoothstep(.235,.255,y));
     half rib=max(1-smoothstep(.012,.024,abs(y-.255)),1-smoothstep(.010,.024,abs(y-.865)));
     c=lerp(c,half3(.071,.084,.086),max(rib,seam*.78));
    }
    if(_Style==2)
    {
     float axis=dot(i.world.xz,float2(.707,.707));
     float t=frac(axis/4.40);
     half top=smoothstep(.35,.90,n.y);
     float width=max(fwidth(t),.002);
     half groove=1-smoothstep(.005,.009+width,min(t,1-t));
     c*=lerp(.66,1.22,top);
     c*=1-groove*.27;
     // Small amber studs on the cap, kept apart from lane paint and collision.
     float2 p=i.world.xz/4.40;
     float2 cell=frac(p+.27)-.5;
     half stud=(1-smoothstep(.025,.042+max(fwidth(p.x),fwidth(p.y)),max(abs(cell.x),abs(cell.y))))*top;
     c=lerp(c,half3(.69,.26,.045),stud*.85);
    }
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    Light l=GetMainLight(ComputeScreenPos(TransformWorldToHClip(i.world)));
    #else
    Light l=GetMainLight(TransformWorldToShadowCoord(i.world));
    #endif
    half light=.67+.33*saturate(dot(n,l.direction))*lerp(.42,1,l.shadowAttenuation);
    return half4(MixFog(c*light,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}

