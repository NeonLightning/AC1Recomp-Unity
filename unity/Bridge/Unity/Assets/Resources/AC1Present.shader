Shader "Hidden/AC1Present" {
    Properties { _Game ("Frame", 2D) = "black" {} _Previous ("Previous frame", 2D) = "black" {} _Blend ("Frame blend", Float) = 1 }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Game, _Bezel, _Previous;
            float4 _Game_TexelSize;
            float2 _Fit;
            float _Filter, _Scan, _Model, _Blend;
            float4 sampleFrame(float2 uv) {
                float4 current=tex2D(_Game,uv);
                if (_Blend>=1) return current;
                return lerp(tex2D(_Previous,uv),current,_Blend);
            }
            float4 outputColor(float3 c,float2 uv) {
                float2 t=abs(_Game_TexelSize.xy);
                if (_Model>1.5 && _Model<2.5) {
                    c.r=lerp(c.r,sampleFrame(uv+float2(t.x,0)).r,.45);
                    c.b=lerp(c.b,sampleFrame(uv-float2(t.x,0)).b,.45);
                }
                if (_Model>2.5) {
                    float channel=fmod(floor(uv.x*_ScreenParams.x),3);
                    c*=.82+.18*step(abs(channel-float3(0,1,2)),.1);
                }
                float wave=.5+.5*cos(uv.y*6.2831853*240);
                return float4(c*(1-wave*max(_Scan,_Model==1?.18:0)),1);
            }
            float luma(float3 c) { return dot(c, float3(.299,.587,.114)); }
            float4 frag(v2f_img input) : SV_Target {
                float2 uv = (input.uv - .5) * _Fit + .5;
                if (any(uv < 0) || any(uv > 1)) return float4(tex2D(_Bezel,input.uv).rgb,1);
                uv.y = 1 - uv.y;
                float3 center = sampleFrame(uv).rgb;
                if (_Filter < .5) return outputColor(center,uv);
                // Edge-directed low-pass along the local contour. Avoid blending across edges.
                float2 t = _Game_TexelSize.xy;
                float n = luma(sampleFrame(uv + float2(0,t.y)).rgb);
                float s = luma(sampleFrame(uv - float2(0,t.y)).rgb);
                float e = luma(sampleFrame(uv + float2(t.x,0)).rgb);
                float w = luma(sampleFrame(uv - float2(t.x,0)).rgb);
                float2 tangent = float2(n-s,w-e);
                float contrast = max(abs(tangent.x),abs(tangent.y));
                float2 offset = .65*t*tangent/max(.01,contrast);
                float3 pair = .5*(sampleFrame(uv+offset).rgb+sampleFrame(uv-offset).rgb);
                return outputColor(lerp(center,pair,.6*smoothstep(.06,.35,contrast)),uv);
            }
            ENDCG
        }
    }
}
