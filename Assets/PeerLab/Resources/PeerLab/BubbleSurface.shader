Shader "PeerLab/Bubble Surface"
{
    Properties { _Color ("Bubble color", Color) = (0.18,0.5,0.42,1) }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass {
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct vtx {float4 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct varying {float4 vertex:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO};
            varying vert(vtx v) {
                UNITY_SETUP_INSTANCE_ID(v); varying o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            fixed4 frag(varying i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float grazing=1-saturate(dot(normalize(i.normal),normalize(_WorldSpaceCameraPos-i.world)));
                return fixed4(_Color.rgb,0.037+0.48*pow(grazing,3.5));
            }
            ENDCG
        }
    }
}
