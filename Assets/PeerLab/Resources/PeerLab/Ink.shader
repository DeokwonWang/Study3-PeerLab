Shader "PeerLab/Ink"
{
    Properties {
        _Color ("Ink", Color) = (1,1,1,1)
        _Shape ("Round shading", Range(0,1)) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color;
            half _Shape;
            struct vtx { float4 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct varying { float4 vertex:SV_POSITION; half shade:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            varying vert(vtx v) {
                UNITY_SETUP_INSTANCE_ID(v);
                varying o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.shade=1;
                if(_Shape>.5) {
                    half3 n=normalize(UnityObjectToWorldNormal(v.normal));
                    o.shade=0.78+0.22*max(0,dot(n,normalize(float3(-0.33,0.69,-0.63))));
                }
                return o;
            }
            fixed4 frag(varying i):SV_Target { return fixed4(_Color.rgb*i.shade,1); }
            ENDCG
        }
    }
}
