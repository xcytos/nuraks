\#pragma pack\_matrix(row\_major)

\#ifdef SLANG\_HLSL\_ENABLE\_NVAPI

\#include "nvHLSLExtns.h"

\#endif



\#ifndef \_\_DXC\_VERSION\_MAJOR

// warning X3557: loop doesn't seem to do anything, forcing loop to unroll

\#pragma warning(disable : 3557)

\#endif





\#line 5 "rendering.slang"

RWTexture2D<float4 > outputTexture\_0 : register(u0);





\#line 5

struct GlobalParams\_0

{

&#x20;   float time\_0;

&#x20;   float4 mousePosition\_0;

};





\#line 5

cbuffer globalParams\_0 : register(b0)

{

&#x20;   GlobalParams\_0 globalParams\_0;

}



\#line 5

struct s\_bwdCallableCtx\_sqrt\_0

{

&#x20;   float \_S1;

};





\#line 50 "/user.slang"

struct DiffPair\_float\_0

{

&#x20;   float primal\_0;

&#x20;   float differential\_0;

};





\#line 1 "token paste"

void \_d\_sqrt\_0(inout DiffPair\_float\_0 dpx\_0, float dOut\_0)

{



\#line 57069 "UNARY\_DERIVATIVE\_IMPL"

&#x20;   float \_S2 = 0.5f / sqrt(max(1.00000001168609742e-07f, dpx\_0.primal\_0)) \* dOut\_0;



\#line 57069

&#x20;   dpx\_0.primal\_0 = dpx\_0.primal\_0;



\#line 57069

&#x20;   dpx\_0.differential\_0 = \_S2;







&#x20;   return;

}





\#line 57073

void s\_bwdProp\_sqrt\_0(s\_bwdCallableCtx\_sqrt\_0 ctx\_0, out float d\_x\_0, float d\_out\_0)

{



\#line 15029 "hlsl.meta.slang"

&#x20;   DiffPair\_float\_0 \_S3;



\#line 15029

&#x20;   \_S3.primal\_0 = ctx\_0.\_S1;



\#line 15029

&#x20;   \_d\_sqrt\_0(\_S3, d\_out\_0);



\#line 15029

&#x20;   d\_x\_0 = \_S3.differential\_0;



\#line 15029

&#x20;   return;

}





\#line 2342 "diff.meta.slang"

struct Tuple\_0

{

&#x20;   float value0\_0;

};





\#line 10399 "hlsl.meta.slang"

Tuple\_0 s\_apply\_exp\_0(float x\_0)

{



\#line 10399

&#x20;   Tuple\_0 \_S4 = { exp(x\_0) };



\#line 10399

&#x20;   return \_S4;

}





\#line 10399

struct s\_bwdCallableCtx\_exp\_0

{

&#x20;   float \_S5;

};





\#line 1 "token paste"

void \_d\_exp\_0(inout DiffPair\_float\_0 dpx\_1, float dOut\_1)

{



\#line 57069 "UNARY\_DERIVATIVE\_IMPL"

&#x20;   float \_S6 = exp(dpx\_1.primal\_0) \* dOut\_1;



\#line 57069

&#x20;   dpx\_1.primal\_0 = dpx\_1.primal\_0;



\#line 57069

&#x20;   dpx\_1.differential\_0 = \_S6;







&#x20;   return;

}





\#line 57073

void s\_bwdProp\_exp\_0(s\_bwdCallableCtx\_exp\_0 ctx\_1, out float d\_x\_1, float d\_out\_1)

{



\#line 10399 "hlsl.meta.slang"

&#x20;   DiffPair\_float\_0 \_S7;



\#line 10399

&#x20;   \_S7.primal\_0 = ctx\_1.\_S5;



\#line 10399

&#x20;   \_d\_exp\_0(\_S7, d\_out\_1);



\#line 10399

&#x20;   d\_x\_1 = \_S7.differential\_0;



\#line 10399

&#x20;   return;

}





\#line 10399

struct Tuple\_1

{

&#x20;   float value0\_1;

};





\#line 10027

Tuple\_1 s\_apply\_dot\_0(float2 x\_1, float2 y\_0)

{



\#line 10027

&#x20;   Tuple\_1 \_S8 = { dot(x\_1, y\_0) };



\#line 10027

&#x20;   return \_S8;

}





\#line 10027

struct s\_bwdCallableCtx\_dot\_0

{

&#x20;   float2 \_S9;

&#x20;   float2 \_S10;

};





\#line 713 "core"

struct DiffPair\_vectorx3Cfloatx2C2x3E\_0

{

&#x20;   float2 primal\_0;

&#x20;   float2 differential\_0;

};





\#line 1609 "diff.meta.slang"

void \_d\_dot\_0(inout DiffPair\_vectorx3Cfloatx2C2x3E\_0 dpx\_2, inout DiffPair\_vectorx3Cfloatx2C2x3E\_0 dpy\_0, float dOut\_2)

{

&#x20;   float2 x\_d\_result\_0;







&#x20;   x\_d\_result\_0\[int(0)] = dpy\_0.primal\_0\[int(0)] \* dOut\_2;



\#line 1611

&#x20;   float2 y\_d\_result\_0;



\#line 1616

&#x20;   y\_d\_result\_0\[int(0)] = dpx\_2.primal\_0\[int(0)] \* dOut\_2;



\#line 1615

&#x20;   x\_d\_result\_0\[int(1)] = dpy\_0.primal\_0\[int(1)] \* dOut\_2;

&#x20;   y\_d\_result\_0\[int(1)] = dpx\_2.primal\_0\[int(1)] \* dOut\_2;



\#line 1616

&#x20;   dpx\_2.primal\_0 = dpx\_2.primal\_0;



\#line 1616

&#x20;   dpx\_2.differential\_0 = x\_d\_result\_0;



\#line 1616

&#x20;   dpy\_0.primal\_0 = dpy\_0.primal\_0;



\#line 1616

&#x20;   dpy\_0.differential\_0 = y\_d\_result\_0;







&#x20;   return;

}





\#line 1620

void s\_bwdProp\_dot\_0(s\_bwdCallableCtx\_dot\_0 ctx\_2, out float2 d\_x\_2, out float2 d\_y\_0, float d\_out\_2)

{



\#line 10027 "hlsl.meta.slang"

&#x20;   DiffPair\_vectorx3Cfloatx2C2x3E\_0 \_S11;



\#line 10027

&#x20;   \_S11.primal\_0 = ctx\_2.\_S9;



\#line 10027

&#x20;   DiffPair\_vectorx3Cfloatx2C2x3E\_0 \_S12;



\#line 10027

&#x20;   \_S12.primal\_0 = ctx\_2.\_S10;



\#line 10027

&#x20;   \_d\_dot\_0(\_S11, \_S12, d\_out\_2);



\#line 10027

&#x20;   d\_x\_2 = \_S11.differential\_0;



\#line 10027

&#x20;   d\_y\_0 = \_S12.differential\_0;



\#line 10027

&#x20;   return;

}





\#line 10027

struct Tuple\_2

{

&#x20;   float value0\_2;

};





\#line 12322

Tuple\_2 s\_apply\_lerp\_0(float x\_2, float y\_1, float s\_0)

{



\#line 12322

&#x20;   Tuple\_2 \_S13 = { lerp(x\_2, y\_1, s\_0) };



\#line 12322

&#x20;   return \_S13;

}





\#line 12322

struct Tuple\_3

{

&#x20;   float value0\_3;

};





\#line 9173

Tuple\_3 s\_apply\_cos\_0(float x\_3)

{



\#line 9173

&#x20;   Tuple\_3 \_S14 = { cos(x\_3) };



\#line 9173

&#x20;   return \_S14;

}





\#line 9173

struct s\_bwdCallableCtx\_cos\_0

{

&#x20;   float \_S15;

};





\#line 1 "token paste"

void \_d\_cos\_0(inout DiffPair\_float\_0 dpx\_3, float dOut\_3)

{



\#line 57069 "UNARY\_DERIVATIVE\_IMPL"

&#x20;   float \_S16 = - sin(dpx\_3.primal\_0) \* dOut\_3;



\#line 57069

&#x20;   dpx\_3.primal\_0 = dpx\_3.primal\_0;



\#line 57069

&#x20;   dpx\_3.differential\_0 = \_S16;







&#x20;   return;

}





\#line 57073

void s\_bwdProp\_cos\_0(s\_bwdCallableCtx\_cos\_0 ctx\_3, out float d\_x\_3, float d\_out\_3)

{



\#line 9173 "hlsl.meta.slang"

&#x20;   DiffPair\_float\_0 \_S17;



\#line 9173

&#x20;   \_S17.primal\_0 = ctx\_3.\_S15;



\#line 9173

&#x20;   \_d\_cos\_0(\_S17, d\_out\_3);



\#line 9173

&#x20;   d\_x\_3 = \_S17.differential\_0;



\#line 9173

&#x20;   return;

}





\#line 9173

struct Tuple\_4

{

&#x20;   float value0\_4;

};





\#line 9173

Tuple\_4 s\_apply\_sin\_0(float x\_4)

{



\#line 14729

&#x20;   Tuple\_4 \_S18 = { sin(x\_4) };



\#line 14729

&#x20;   return \_S18;

}





\#line 14729

struct s\_bwdCallableCtx\_sin\_0

{

&#x20;   float \_S19;

};





\#line 1 "token paste"

void \_d\_sin\_0(inout DiffPair\_float\_0 dpx\_4, float dOut\_4)

{



\#line 57069 "UNARY\_DERIVATIVE\_IMPL"

&#x20;   float \_S20 = cos(dpx\_4.primal\_0) \* dOut\_4;



\#line 57069

&#x20;   dpx\_4.primal\_0 = dpx\_4.primal\_0;



\#line 57069

&#x20;   dpx\_4.differential\_0 = \_S20;







&#x20;   return;

}





\#line 57073

void s\_bwdProp\_sin\_0(s\_bwdCallableCtx\_sin\_0 ctx\_4, out float d\_x\_4, float d\_out\_4)

{



\#line 14729 "hlsl.meta.slang"

&#x20;   DiffPair\_float\_0 \_S21;



\#line 14729

&#x20;   \_S21.primal\_0 = ctx\_4.\_S19;



\#line 14729

&#x20;   \_d\_sin\_0(\_S21, d\_out\_4);



\#line 14729

&#x20;   d\_x\_4 = \_S21.differential\_0;



\#line 14729

&#x20;   return;

}





\#line 14729

struct Tuple\_5

{

&#x20;   float value0\_5;

};





\#line 12282

Tuple\_5 s\_apply\_length\_0(float2 x\_5)

{



\#line 12282

&#x20;   Tuple\_5 \_S22 = { length(x\_5) };



\#line 12282

&#x20;   return \_S22;

}





\#line 12282

struct s\_bwdCallableCtx\_length\_0

{

&#x20;   float2 \_S23;

};





\#line 97 "/user.slang"

struct s\_paramCtx\_s\_bwdCallableCtx\_length\_impl\_0

{

&#x20;   float2 value0\_6;

};





\#line 97

struct s\_bwdCallableCtx\_length\_impl\_0

{

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_length\_impl\_0 value0\_7;

};





\#line 97

void s\_bwdProp\_length\_impl\_0(s\_bwdCallableCtx\_length\_impl\_0 \_S24, out float2 \_S25, float \_S26)

{



\#line 97

&#x20;   float \_S27 = \_S24.value0\_7.value0\_6\[int(0)];



\#line 97

&#x20;   float \_S28 = \_S24.value0\_7.value0\_6\[int(1)];



\#line 2344 "diff.meta.slang"

&#x20;   s\_bwdCallableCtx\_sqrt\_0 \_S29;



\#line 2344

&#x20;   \_S29.\_S1 = \_S27 \* \_S27 + \_S28 \* \_S28;



\#line 2344

&#x20;   float \_S30 = 0.0f;



\#line 2344

&#x20;   s\_bwdProp\_sqrt\_0(\_S29, \_S30, \_S26);



\#line 2344

&#x20;   float \_S31 = \_S24.value0\_7.value0\_6\[int(1)] \* \_S30;



\#line 1322 "core.meta.slang"

&#x20;   float \_S32 = \_S31 + \_S31;



\#line 1322

&#x20;   float \_S33 = \_S24.value0\_7.value0\_6\[int(0)] \* \_S30;



\#line 1322

&#x20;   float \_S34 = \_S33 + \_S33;



\#line 2337 "diff.meta.slang"

&#x20;   float2 \_S35 = (float2)0.0f;



\#line 2337

&#x20;   \_S35\[int(1)] = \_S32;



\#line 2337

&#x20;   \_S35\[int(0)] = \_S34;



\#line 2337

&#x20;   \_S25 = \_S35;



\#line 2337

&#x20;   return;

}





\#line 2337

void \_S36(inout DiffPair\_vectorx3Cfloatx2C2x3E\_0 \_S37, float \_S38)

{



\#line 2337

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_length\_impl\_0 \_S39;



\#line 2337

&#x20;   \_S39.value0\_6 = \_S37.primal\_0;



\#line 2337

&#x20;   s\_bwdCallableCtx\_length\_impl\_0 \_S40 = { \_S39 };



\#line 2337

&#x20;   s\_bwdProp\_length\_impl\_0(\_S40, \_S37.differential\_0, \_S38);



\#line 2337

&#x20;   return;

}





\#line 2337

void s\_bwdProp\_length\_0(s\_bwdCallableCtx\_length\_0 ctx\_5, out float2 d\_x\_5, float d\_out\_5)

{



\#line 12282 "hlsl.meta.slang"

&#x20;   DiffPair\_vectorx3Cfloatx2C2x3E\_0 \_S41;



\#line 12282

&#x20;   \_S41.primal\_0 = ctx\_5.\_S23;



\#line 2363 "diff.meta.slang"

&#x20;   \_S36(\_S41, d\_out\_5);



\#line 2363

&#x20;   d\_x\_5 = \_S41.differential\_0;



\#line 2363

&#x20;   return;

}





\#line 59 "/user.slang"

struct s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0

{

&#x20;   float2 value0\_8;

&#x20;   float2 value1\_0;

&#x20;   float value2\_0;

&#x20;   float value3\_0;

};





\#line 59

struct s\_bwdCallableCtx\_wavedx\_0

{

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 value0\_9;

};





\#line 59

struct s\_minCtx\_s\_bwdCallableCtx\_getwaves\_0

{

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value1\_1;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value3\_1;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value5\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value7\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value9\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value11\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value13\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value15\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value17\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value19\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value21\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value23\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value25\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value27\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value29\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value31\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value33\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value35\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value37\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value39\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value41\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value43\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value45\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value47\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value49\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value51\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value53\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value55\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value57\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value59\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value61\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value63\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value65\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value67\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value69\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value71\_0;

&#x20;   s\_bwdCallableCtx\_wavedx\_0 value73\_0;

};





\#line 59

struct Tuple\_6

{

&#x20;   float value0\_10;

&#x20;   s\_minCtx\_s\_bwdCallableCtx\_getwaves\_0 value1\_2;

};





\#line 59

struct Tuple\_7

{

&#x20;   float2 value0\_11;

};





\#line 59

Tuple\_7 s\_apply\_wavedx\_0(float2 \_S42, float2 \_S43, float \_S44, float \_S45)

{



\#line 30

&#x20;   float x\_6 = s\_apply\_dot\_0(\_S43, \_S42).value0\_1 \* \_S44 + \_S45;



\#line 30

&#x20;   Tuple\_0 \_S46 = s\_apply\_exp\_0(s\_apply\_sin\_0(x\_6).value0\_4 - 1.0f);



\#line 30

&#x20;   Tuple\_7 \_S47;



\#line 30

&#x20;   \_S47.value0\_11 = float2(\_S46.value0\_0, - (\_S46.value0\_0 \* s\_apply\_cos\_0(x\_6).value0\_3));



\#line 30

&#x20;   return \_S47;

}





\#line 30

Tuple\_6 s\_apply\_getwaves\_0(float2 \_S48)

{



\#line 39

&#x20;   float2 \_S49 = (float2)0.0f;



\#line 39

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S50 = { \_S49, \_S49, 0.0f, 0.0f };



\#line 39

&#x20;   s\_bwdCallableCtx\_wavedx\_0 \_S51 = { \_S50 };



\#line 39

&#x20;   s\_minCtx\_s\_bwdCallableCtx\_getwaves\_0 \_S52;



\#line 39

&#x20;   \_S52.value1\_1 = \_S51;



\#line 39

&#x20;   \_S52.value3\_1 = \_S51;



\#line 39

&#x20;   \_S52.value5\_0 = \_S51;



\#line 39

&#x20;   \_S52.value7\_0 = \_S51;



\#line 39

&#x20;   \_S52.value9\_0 = \_S51;



\#line 39

&#x20;   \_S52.value11\_0 = \_S51;



\#line 39

&#x20;   \_S52.value13\_0 = \_S51;



\#line 39

&#x20;   \_S52.value15\_0 = \_S51;



\#line 39

&#x20;   \_S52.value17\_0 = \_S51;



\#line 39

&#x20;   \_S52.value19\_0 = \_S51;



\#line 39

&#x20;   \_S52.value21\_0 = \_S51;



\#line 39

&#x20;   \_S52.value23\_0 = \_S51;



\#line 39

&#x20;   \_S52.value25\_0 = \_S51;



\#line 39

&#x20;   \_S52.value27\_0 = \_S51;



\#line 39

&#x20;   \_S52.value29\_0 = \_S51;



\#line 39

&#x20;   \_S52.value31\_0 = \_S51;



\#line 39

&#x20;   \_S52.value33\_0 = \_S51;



\#line 39

&#x20;   \_S52.value35\_0 = \_S51;



\#line 39

&#x20;   \_S52.value37\_0 = \_S51;



\#line 39

&#x20;   \_S52.value39\_0 = \_S51;



\#line 39

&#x20;   \_S52.value41\_0 = \_S51;



\#line 39

&#x20;   \_S52.value43\_0 = \_S51;



\#line 39

&#x20;   \_S52.value45\_0 = \_S51;



\#line 39

&#x20;   \_S52.value47\_0 = \_S51;



\#line 39

&#x20;   \_S52.value49\_0 = \_S51;



\#line 39

&#x20;   \_S52.value51\_0 = \_S51;



\#line 39

&#x20;   \_S52.value53\_0 = \_S51;



\#line 39

&#x20;   \_S52.value55\_0 = \_S51;



\#line 39

&#x20;   \_S52.value57\_0 = \_S51;



\#line 39

&#x20;   \_S52.value59\_0 = \_S51;



\#line 39

&#x20;   \_S52.value61\_0 = \_S51;



\#line 39

&#x20;   \_S52.value63\_0 = \_S51;



\#line 39

&#x20;   \_S52.value65\_0 = \_S51;



\#line 39

&#x20;   \_S52.value67\_0 = \_S51;



\#line 39

&#x20;   \_S52.value69\_0 = \_S51;



\#line 39

&#x20;   \_S52.value71\_0 = \_S51;



\#line 39

&#x20;   \_S52.value73\_0 = \_S51;

&#x20;   float \_S53 = s\_apply\_length\_0(\_S48).value0\_5 \* 0.10000000149011612f;



\#line 50

&#x20;   float2 p\_0 = float2(s\_apply\_sin\_0(0.0f).value0\_4, s\_apply\_cos\_0(0.0f).value0\_3);





&#x20;   float \_S54 = globalParams\_0.time\_0 \* 5.0f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S55 = s\_apply\_wavedx\_0(\_S48, p\_0, 1.0f, \_S54);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S56;



\#line 53

&#x20;   \_S56.value0\_8 = \_S48;



\#line 53

&#x20;   \_S56.value1\_0 = p\_0;



\#line 53

&#x20;   \_S56.value2\_0 = 1.0f;



\#line 53

&#x20;   \_S56.value3\_0 = \_S54;



\#line 53

&#x20;   \_S52.value1\_1.value0\_9 = \_S56;





&#x20;   float2 \_S57 = \_S48 + p\_0 \* \_S55.value0\_11.y \* 0.37999999523162842f;





&#x20;   float \_S58 = \_S55.value0\_11.x;



\#line 59

&#x20;   Tuple\_2 \_S59 = s\_apply\_lerp\_0(1.0f, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_1 = float2(s\_apply\_sin\_0(1232.39990234375f).value0\_4, s\_apply\_cos\_0(1232.39990234375f).value0\_3);





&#x20;   float \_S60 = globalParams\_0.time\_0 \* 5.35000038146972656f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S61 = s\_apply\_wavedx\_0(\_S57, p\_1, 1.1799999475479126f, \_S60);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S62;



\#line 53

&#x20;   \_S62.value0\_8 = \_S57;



\#line 53

&#x20;   \_S62.value1\_0 = p\_1;



\#line 53

&#x20;   \_S62.value2\_0 = 1.1799999475479126f;



\#line 53

&#x20;   \_S62.value3\_0 = \_S60;



\#line 53

&#x20;   \_S52.value3\_1.value0\_9 = \_S62;





&#x20;   float2 \_S63 = \_S57 + p\_1 \* \_S61.value0\_11.y \* \_S59.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_0 = \_S58 + \_S61.value0\_11.x \* \_S59.value0\_2;

&#x20;   float sumOfWeights\_0 = 1.0f + \_S59.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S64 = s\_apply\_lerp\_0(\_S59.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_2 = float2(s\_apply\_sin\_0(2464.7998046875f).value0\_4, s\_apply\_cos\_0(2464.7998046875f).value0\_3);





&#x20;   float \_S65 = globalParams\_0.time\_0 \* 5.72450065612792969f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S66 = s\_apply\_wavedx\_0(\_S63, p\_2, 1.39239990711212158f, \_S65);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S67;



\#line 53

&#x20;   \_S67.value0\_8 = \_S63;



\#line 53

&#x20;   \_S67.value1\_0 = p\_2;



\#line 53

&#x20;   \_S67.value2\_0 = 1.39239990711212158f;



\#line 53

&#x20;   \_S67.value3\_0 = \_S65;



\#line 53

&#x20;   \_S52.value5\_0.value0\_9 = \_S67;





&#x20;   float2 \_S68 = \_S63 + p\_2 \* \_S66.value0\_11.y \* \_S64.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_1 = sumOfValues\_0 + \_S66.value0\_11.x \* \_S64.value0\_2;

&#x20;   float sumOfWeights\_1 = sumOfWeights\_0 + \_S64.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S69 = s\_apply\_lerp\_0(\_S64.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_3 = float2(s\_apply\_sin\_0(3697.19970703125f).value0\_4, s\_apply\_cos\_0(3697.19970703125f).value0\_3);





&#x20;   float \_S70 = globalParams\_0.time\_0 \* 6.12521600723266602f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S71 = s\_apply\_wavedx\_0(\_S68, p\_3, 1.64303183555603027f, \_S70);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S72;



\#line 53

&#x20;   \_S72.value0\_8 = \_S68;



\#line 53

&#x20;   \_S72.value1\_0 = p\_3;



\#line 53

&#x20;   \_S72.value2\_0 = 1.64303183555603027f;



\#line 53

&#x20;   \_S72.value3\_0 = \_S70;



\#line 53

&#x20;   \_S52.value7\_0.value0\_9 = \_S72;





&#x20;   float2 \_S73 = \_S68 + p\_3 \* \_S71.value0\_11.y \* \_S69.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_2 = sumOfValues\_1 + \_S71.value0\_11.x \* \_S69.value0\_2;

&#x20;   float sumOfWeights\_2 = sumOfWeights\_1 + \_S69.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S74 = s\_apply\_lerp\_0(\_S69.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_4 = float2(s\_apply\_sin\_0(4929.599609375f).value0\_4, s\_apply\_cos\_0(4929.599609375f).value0\_3);





&#x20;   float \_S75 = globalParams\_0.time\_0 \* 6.55398130416870117f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S76 = s\_apply\_wavedx\_0(\_S73, p\_4, 1.93877744674682617f, \_S75);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S77;



\#line 53

&#x20;   \_S77.value0\_8 = \_S73;



\#line 53

&#x20;   \_S77.value1\_0 = p\_4;



\#line 53

&#x20;   \_S77.value2\_0 = 1.93877744674682617f;



\#line 53

&#x20;   \_S77.value3\_0 = \_S75;



\#line 53

&#x20;   \_S52.value9\_0.value0\_9 = \_S77;





&#x20;   float2 \_S78 = \_S73 + p\_4 \* \_S76.value0\_11.y \* \_S74.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_3 = sumOfValues\_2 + \_S76.value0\_11.x \* \_S74.value0\_2;

&#x20;   float sumOfWeights\_3 = sumOfWeights\_2 + \_S74.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S79 = s\_apply\_lerp\_0(\_S74.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_5 = float2(s\_apply\_sin\_0(6161.99951171875f).value0\_4, s\_apply\_cos\_0(6161.99951171875f).value0\_3);





&#x20;   float \_S80 = globalParams\_0.time\_0 \* 7.01276016235351562f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S81 = s\_apply\_wavedx\_0(\_S78, p\_5, 2.28775739669799805f, \_S80);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S82;



\#line 53

&#x20;   \_S82.value0\_8 = \_S78;



\#line 53

&#x20;   \_S82.value1\_0 = p\_5;



\#line 53

&#x20;   \_S82.value2\_0 = 2.28775739669799805f;



\#line 53

&#x20;   \_S82.value3\_0 = \_S80;



\#line 53

&#x20;   \_S52.value11\_0.value0\_9 = \_S82;





&#x20;   float2 \_S83 = \_S78 + p\_5 \* \_S81.value0\_11.y \* \_S79.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_4 = sumOfValues\_3 + \_S81.value0\_11.x \* \_S79.value0\_2;

&#x20;   float sumOfWeights\_4 = sumOfWeights\_3 + \_S79.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S84 = s\_apply\_lerp\_0(\_S79.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_6 = float2(s\_apply\_sin\_0(7394.3994140625f).value0\_4, s\_apply\_cos\_0(7394.3994140625f).value0\_3);





&#x20;   float \_S85 = globalParams\_0.time\_0 \* 7.50365352630615234f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S86 = s\_apply\_wavedx\_0(\_S83, p\_6, 2.69955348968505859f, \_S85);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S87;



\#line 53

&#x20;   \_S87.value0\_8 = \_S83;



\#line 53

&#x20;   \_S87.value1\_0 = p\_6;



\#line 53

&#x20;   \_S87.value2\_0 = 2.69955348968505859f;



\#line 53

&#x20;   \_S87.value3\_0 = \_S85;



\#line 53

&#x20;   \_S52.value13\_0.value0\_9 = \_S87;





&#x20;   float2 \_S88 = \_S83 + p\_6 \* \_S86.value0\_11.y \* \_S84.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_5 = sumOfValues\_4 + \_S86.value0\_11.x \* \_S84.value0\_2;

&#x20;   float sumOfWeights\_5 = sumOfWeights\_4 + \_S84.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S89 = s\_apply\_lerp\_0(\_S84.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_7 = float2(s\_apply\_sin\_0(8626.798828125f).value0\_4, s\_apply\_cos\_0(8626.798828125f).value0\_3);





&#x20;   float \_S90 = globalParams\_0.time\_0 \* 8.02890968322753906f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S91 = s\_apply\_wavedx\_0(\_S88, p\_7, 3.18547296524047852f, \_S90);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S92;



\#line 53

&#x20;   \_S92.value0\_8 = \_S88;



\#line 53

&#x20;   \_S92.value1\_0 = p\_7;



\#line 53

&#x20;   \_S92.value2\_0 = 3.18547296524047852f;



\#line 53

&#x20;   \_S92.value3\_0 = \_S90;



\#line 53

&#x20;   \_S52.value15\_0.value0\_9 = \_S92;





&#x20;   float2 \_S93 = \_S88 + p\_7 \* \_S91.value0\_11.y \* \_S89.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_6 = sumOfValues\_5 + \_S91.value0\_11.x \* \_S89.value0\_2;

&#x20;   float sumOfWeights\_6 = sumOfWeights\_5 + \_S89.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S94 = s\_apply\_lerp\_0(\_S89.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_8 = float2(s\_apply\_sin\_0(9859.19921875f).value0\_4, s\_apply\_cos\_0(9859.19921875f).value0\_3);





&#x20;   float \_S95 = globalParams\_0.time\_0 \* 8.59093379974365234f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S96 = s\_apply\_wavedx\_0(\_S93, p\_8, 3.75885796546936035f, \_S95);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S97;



\#line 53

&#x20;   \_S97.value0\_8 = \_S93;



\#line 53

&#x20;   \_S97.value1\_0 = p\_8;



\#line 53

&#x20;   \_S97.value2\_0 = 3.75885796546936035f;



\#line 53

&#x20;   \_S97.value3\_0 = \_S95;



\#line 53

&#x20;   \_S52.value17\_0.value0\_9 = \_S97;





&#x20;   float2 \_S98 = \_S93 + p\_8 \* \_S96.value0\_11.y \* \_S94.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_7 = sumOfValues\_6 + \_S96.value0\_11.x \* \_S94.value0\_2;

&#x20;   float sumOfWeights\_7 = sumOfWeights\_6 + \_S94.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S99 = s\_apply\_lerp\_0(\_S94.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_9 = float2(s\_apply\_sin\_0(11091.599609375f).value0\_4, s\_apply\_cos\_0(11091.599609375f).value0\_3);





&#x20;   float \_S100 = globalParams\_0.time\_0 \* 9.19229984283447266f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S101 = s\_apply\_wavedx\_0(\_S98, p\_9, 4.43545198440551758f, \_S100);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S102;



\#line 53

&#x20;   \_S102.value0\_8 = \_S98;



\#line 53

&#x20;   \_S102.value1\_0 = p\_9;



\#line 53

&#x20;   \_S102.value2\_0 = 4.43545198440551758f;



\#line 53

&#x20;   \_S102.value3\_0 = \_S100;



\#line 53

&#x20;   \_S52.value19\_0.value0\_9 = \_S102;





&#x20;   float2 \_S103 = \_S98 + p\_9 \* \_S101.value0\_11.y \* \_S99.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_8 = sumOfValues\_7 + \_S101.value0\_11.x \* \_S99.value0\_2;

&#x20;   float sumOfWeights\_8 = sumOfWeights\_7 + \_S99.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S104 = s\_apply\_lerp\_0(\_S99.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_10 = float2(s\_apply\_sin\_0(12324.0f).value0\_4, s\_apply\_cos\_0(12324.0f).value0\_3);





&#x20;   float \_S105 = globalParams\_0.time\_0 \* 9.83576107025146484f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S106 = s\_apply\_wavedx\_0(\_S103, p\_10, 5.23383331298828125f, \_S105);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S107;



\#line 53

&#x20;   \_S107.value0\_8 = \_S103;



\#line 53

&#x20;   \_S107.value1\_0 = p\_10;



\#line 53

&#x20;   \_S107.value2\_0 = 5.23383331298828125f;



\#line 53

&#x20;   \_S107.value3\_0 = \_S105;



\#line 53

&#x20;   \_S52.value21\_0.value0\_9 = \_S107;





&#x20;   float2 \_S108 = \_S103 + p\_10 \* \_S106.value0\_11.y \* \_S104.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_9 = sumOfValues\_8 + \_S106.value0\_11.x \* \_S104.value0\_2;

&#x20;   float sumOfWeights\_9 = sumOfWeights\_8 + \_S104.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S109 = s\_apply\_lerp\_0(\_S104.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_11 = float2(s\_apply\_sin\_0(13556.400390625f).value0\_4, s\_apply\_cos\_0(13556.400390625f).value0\_3);





&#x20;   float \_S110 = globalParams\_0.time\_0 \* 10.52426528930664062f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S111 = s\_apply\_wavedx\_0(\_S108, p\_11, 6.17592287063598633f, \_S110);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S112;



\#line 53

&#x20;   \_S112.value0\_8 = \_S108;



\#line 53

&#x20;   \_S112.value1\_0 = p\_11;



\#line 53

&#x20;   \_S112.value2\_0 = 6.17592287063598633f;



\#line 53

&#x20;   \_S112.value3\_0 = \_S110;



\#line 53

&#x20;   \_S52.value23\_0.value0\_9 = \_S112;





&#x20;   float2 \_S113 = \_S108 + p\_11 \* \_S111.value0\_11.y \* \_S109.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_10 = sumOfValues\_9 + \_S111.value0\_11.x \* \_S109.value0\_2;

&#x20;   float sumOfWeights\_10 = sumOfWeights\_9 + \_S109.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S114 = s\_apply\_lerp\_0(\_S109.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_12 = float2(s\_apply\_sin\_0(14788.80078125f).value0\_4, s\_apply\_cos\_0(14788.80078125f).value0\_3);





&#x20;   float \_S115 = globalParams\_0.time\_0 \* 11.26096439361572266f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S116 = s\_apply\_wavedx\_0(\_S113, p\_12, 7.28758859634399414f, \_S115);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S117;



\#line 53

&#x20;   \_S117.value0\_8 = \_S113;



\#line 53

&#x20;   \_S117.value1\_0 = p\_12;



\#line 53

&#x20;   \_S117.value2\_0 = 7.28758859634399414f;



\#line 53

&#x20;   \_S117.value3\_0 = \_S115;



\#line 53

&#x20;   \_S52.value25\_0.value0\_9 = \_S117;





&#x20;   float2 \_S118 = \_S113 + p\_12 \* \_S116.value0\_11.y \* \_S114.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_11 = sumOfValues\_10 + \_S116.value0\_11.x \* \_S114.value0\_2;

&#x20;   float sumOfWeights\_11 = sumOfWeights\_10 + \_S114.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S119 = s\_apply\_lerp\_0(\_S114.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_13 = float2(s\_apply\_sin\_0(16021.201171875f).value0\_4, s\_apply\_cos\_0(16021.201171875f).value0\_3);





&#x20;   float \_S120 = globalParams\_0.time\_0 \* 12.04923248291015625f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S121 = s\_apply\_wavedx\_0(\_S118, p\_13, 8.59935379028320312f, \_S120);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S122;



\#line 53

&#x20;   \_S122.value0\_8 = \_S118;



\#line 53

&#x20;   \_S122.value1\_0 = p\_13;



\#line 53

&#x20;   \_S122.value2\_0 = 8.59935379028320312f;



\#line 53

&#x20;   \_S122.value3\_0 = \_S120;



\#line 53

&#x20;   \_S52.value27\_0.value0\_9 = \_S122;





&#x20;   float2 \_S123 = \_S118 + p\_13 \* \_S121.value0\_11.y \* \_S119.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_12 = sumOfValues\_11 + \_S121.value0\_11.x \* \_S119.value0\_2;

&#x20;   float sumOfWeights\_12 = sumOfWeights\_11 + \_S119.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S124 = s\_apply\_lerp\_0(\_S119.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_14 = float2(s\_apply\_sin\_0(17253.6015625f).value0\_4, s\_apply\_cos\_0(17253.6015625f).value0\_3);





&#x20;   float \_S125 = globalParams\_0.time\_0 \* 12.89267921447753906f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S126 = s\_apply\_wavedx\_0(\_S123, p\_14, 10.14723682403564453f, \_S125);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S127;



\#line 53

&#x20;   \_S127.value0\_8 = \_S123;



\#line 53

&#x20;   \_S127.value1\_0 = p\_14;



\#line 53

&#x20;   \_S127.value2\_0 = 10.14723682403564453f;



\#line 53

&#x20;   \_S127.value3\_0 = \_S125;



\#line 53

&#x20;   \_S52.value29\_0.value0\_9 = \_S127;





&#x20;   float2 \_S128 = \_S123 + p\_14 \* \_S126.value0\_11.y \* \_S124.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_13 = sumOfValues\_12 + \_S126.value0\_11.x \* \_S124.value0\_2;

&#x20;   float sumOfWeights\_13 = sumOfWeights\_12 + \_S124.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S129 = s\_apply\_lerp\_0(\_S124.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_15 = float2(s\_apply\_sin\_0(18486.001953125f).value0\_4, s\_apply\_cos\_0(18486.001953125f).value0\_3);





&#x20;   float \_S130 = globalParams\_0.time\_0 \* 13.79516696929931641f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S131 = s\_apply\_wavedx\_0(\_S128, p\_15, 11.97373867034912109f, \_S130);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S132;



\#line 53

&#x20;   \_S132.value0\_8 = \_S128;



\#line 53

&#x20;   \_S132.value1\_0 = p\_15;



\#line 53

&#x20;   \_S132.value2\_0 = 11.97373867034912109f;



\#line 53

&#x20;   \_S132.value3\_0 = \_S130;



\#line 53

&#x20;   \_S52.value31\_0.value0\_9 = \_S132;





&#x20;   float2 \_S133 = \_S128 + p\_15 \* \_S131.value0\_11.y \* \_S129.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_14 = sumOfValues\_13 + \_S131.value0\_11.x \* \_S129.value0\_2;

&#x20;   float sumOfWeights\_14 = sumOfWeights\_13 + \_S129.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S134 = s\_apply\_lerp\_0(\_S129.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_16 = float2(s\_apply\_sin\_0(19718.40234375f).value0\_4, s\_apply\_cos\_0(19718.40234375f).value0\_3);





&#x20;   float \_S135 = globalParams\_0.time\_0 \* 14.76082897186279297f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S136 = s\_apply\_wavedx\_0(\_S133, p\_16, 14.12901115417480469f, \_S135);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S137;



\#line 53

&#x20;   \_S137.value0\_8 = \_S133;



\#line 53

&#x20;   \_S137.value1\_0 = p\_16;



\#line 53

&#x20;   \_S137.value2\_0 = 14.12901115417480469f;



\#line 53

&#x20;   \_S137.value3\_0 = \_S135;



\#line 53

&#x20;   \_S52.value33\_0.value0\_9 = \_S137;





&#x20;   float2 \_S138 = \_S133 + p\_16 \* \_S136.value0\_11.y \* \_S134.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_15 = sumOfValues\_14 + \_S136.value0\_11.x \* \_S134.value0\_2;

&#x20;   float sumOfWeights\_15 = sumOfWeights\_14 + \_S134.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S139 = s\_apply\_lerp\_0(\_S134.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_17 = float2(s\_apply\_sin\_0(20950.802734375f).value0\_4, s\_apply\_cos\_0(20950.802734375f).value0\_3);





&#x20;   float \_S140 = globalParams\_0.time\_0 \* 15.79408740997314453f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S141 = s\_apply\_wavedx\_0(\_S138, p\_17, 16.67223167419433594f, \_S140);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S142;



\#line 53

&#x20;   \_S142.value0\_8 = \_S138;



\#line 53

&#x20;   \_S142.value1\_0 = p\_17;



\#line 53

&#x20;   \_S142.value2\_0 = 16.67223167419433594f;



\#line 53

&#x20;   \_S142.value3\_0 = \_S140;



\#line 53

&#x20;   \_S52.value35\_0.value0\_9 = \_S142;





&#x20;   float2 \_S143 = \_S138 + p\_17 \* \_S141.value0\_11.y \* \_S139.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_16 = sumOfValues\_15 + \_S141.value0\_11.x \* \_S139.value0\_2;

&#x20;   float sumOfWeights\_16 = sumOfWeights\_15 + \_S139.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S144 = s\_apply\_lerp\_0(\_S139.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_18 = float2(s\_apply\_sin\_0(22183.203125f).value0\_4, s\_apply\_cos\_0(22183.203125f).value0\_3);





&#x20;   float \_S145 = globalParams\_0.time\_0 \* 16.8996734619140625f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S146 = s\_apply\_wavedx\_0(\_S143, p\_18, 19.6732330322265625f, \_S145);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S147;



\#line 53

&#x20;   \_S147.value0\_8 = \_S143;



\#line 53

&#x20;   \_S147.value1\_0 = p\_18;



\#line 53

&#x20;   \_S147.value2\_0 = 19.6732330322265625f;



\#line 53

&#x20;   \_S147.value3\_0 = \_S145;



\#line 53

&#x20;   \_S52.value37\_0.value0\_9 = \_S147;





&#x20;   float2 \_S148 = \_S143 + p\_18 \* \_S146.value0\_11.y \* \_S144.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_17 = sumOfValues\_16 + \_S146.value0\_11.x \* \_S144.value0\_2;

&#x20;   float sumOfWeights\_17 = sumOfWeights\_16 + \_S144.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S149 = s\_apply\_lerp\_0(\_S144.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_19 = float2(s\_apply\_sin\_0(23415.603515625f).value0\_4, s\_apply\_cos\_0(23415.603515625f).value0\_3);





&#x20;   float \_S150 = globalParams\_0.time\_0 \* 18.08265113830566406f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S151 = s\_apply\_wavedx\_0(\_S148, p\_19, 23.21441459655761719f, \_S150);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S152;



\#line 53

&#x20;   \_S152.value0\_8 = \_S148;



\#line 53

&#x20;   \_S152.value1\_0 = p\_19;



\#line 53

&#x20;   \_S152.value2\_0 = 23.21441459655761719f;



\#line 53

&#x20;   \_S152.value3\_0 = \_S150;



\#line 53

&#x20;   \_S52.value39\_0.value0\_9 = \_S152;





&#x20;   float2 \_S153 = \_S148 + p\_19 \* \_S151.value0\_11.y \* \_S149.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_18 = sumOfValues\_17 + \_S151.value0\_11.x \* \_S149.value0\_2;

&#x20;   float sumOfWeights\_18 = sumOfWeights\_17 + \_S149.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S154 = s\_apply\_lerp\_0(\_S149.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_20 = float2(s\_apply\_sin\_0(24648.00390625f).value0\_4, s\_apply\_cos\_0(24648.00390625f).value0\_3);





&#x20;   float \_S155 = globalParams\_0.time\_0 \* 19.34843826293945312f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S156 = s\_apply\_wavedx\_0(\_S153, p\_20, 27.39300727844238281f, \_S155);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S157;



\#line 53

&#x20;   \_S157.value0\_8 = \_S153;



\#line 53

&#x20;   \_S157.value1\_0 = p\_20;



\#line 53

&#x20;   \_S157.value2\_0 = 27.39300727844238281f;



\#line 53

&#x20;   \_S157.value3\_0 = \_S155;



\#line 53

&#x20;   \_S52.value41\_0.value0\_9 = \_S157;





&#x20;   float2 \_S158 = \_S153 + p\_20 \* \_S156.value0\_11.y \* \_S154.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_19 = sumOfValues\_18 + \_S156.value0\_11.x \* \_S154.value0\_2;

&#x20;   float sumOfWeights\_19 = sumOfWeights\_18 + \_S154.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S159 = s\_apply\_lerp\_0(\_S154.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_21 = float2(s\_apply\_sin\_0(25880.404296875f).value0\_4, s\_apply\_cos\_0(25880.404296875f).value0\_3);





&#x20;   float \_S160 = globalParams\_0.time\_0 \* 20.70282936096191406f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S161 = s\_apply\_wavedx\_0(\_S158, p\_21, 32.3237457275390625f, \_S160);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S162;



\#line 53

&#x20;   \_S162.value0\_8 = \_S158;



\#line 53

&#x20;   \_S162.value1\_0 = p\_21;



\#line 53

&#x20;   \_S162.value2\_0 = 32.3237457275390625f;



\#line 53

&#x20;   \_S162.value3\_0 = \_S160;



\#line 53

&#x20;   \_S52.value43\_0.value0\_9 = \_S162;





&#x20;   float2 \_S163 = \_S158 + p\_21 \* \_S161.value0\_11.y \* \_S159.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_20 = sumOfValues\_19 + \_S161.value0\_11.x \* \_S159.value0\_2;

&#x20;   float sumOfWeights\_20 = sumOfWeights\_19 + \_S159.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S164 = s\_apply\_lerp\_0(\_S159.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_22 = float2(s\_apply\_sin\_0(27112.8046875f).value0\_4, s\_apply\_cos\_0(27112.8046875f).value0\_3);





&#x20;   float \_S165 = globalParams\_0.time\_0 \* 22.15202903747558594f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S166 = s\_apply\_wavedx\_0(\_S163, p\_22, 38.14201736450195312f, \_S165);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S167;



\#line 53

&#x20;   \_S167.value0\_8 = \_S163;



\#line 53

&#x20;   \_S167.value1\_0 = p\_22;



\#line 53

&#x20;   \_S167.value2\_0 = 38.14201736450195312f;



\#line 53

&#x20;   \_S167.value3\_0 = \_S165;



\#line 53

&#x20;   \_S52.value45\_0.value0\_9 = \_S167;





&#x20;   float2 \_S168 = \_S163 + p\_22 \* \_S166.value0\_11.y \* \_S164.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_21 = sumOfValues\_20 + \_S166.value0\_11.x \* \_S164.value0\_2;

&#x20;   float sumOfWeights\_21 = sumOfWeights\_20 + \_S164.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S169 = s\_apply\_lerp\_0(\_S164.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_23 = float2(s\_apply\_sin\_0(28345.205078125f).value0\_4, s\_apply\_cos\_0(28345.205078125f).value0\_3);





&#x20;   float \_S170 = globalParams\_0.time\_0 \* 23.70267295837402344f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S171 = s\_apply\_wavedx\_0(\_S168, p\_23, 45.00757980346679688f, \_S170);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S172;



\#line 53

&#x20;   \_S172.value0\_8 = \_S168;



\#line 53

&#x20;   \_S172.value1\_0 = p\_23;



\#line 53

&#x20;   \_S172.value2\_0 = 45.00757980346679688f;



\#line 53

&#x20;   \_S172.value3\_0 = \_S170;



\#line 53

&#x20;   \_S52.value47\_0.value0\_9 = \_S172;





&#x20;   float2 \_S173 = \_S168 + p\_23 \* \_S171.value0\_11.y \* \_S169.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_22 = sumOfValues\_21 + \_S171.value0\_11.x \* \_S169.value0\_2;

&#x20;   float sumOfWeights\_22 = sumOfWeights\_21 + \_S169.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S174 = s\_apply\_lerp\_0(\_S169.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_24 = float2(s\_apply\_sin\_0(29577.60546875f).value0\_4, s\_apply\_cos\_0(29577.60546875f).value0\_3);





&#x20;   float \_S175 = globalParams\_0.time\_0 \* 25.3618621826171875f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S176 = s\_apply\_wavedx\_0(\_S173, p\_24, 53.10894012451171875f, \_S175);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S177;



\#line 53

&#x20;   \_S177.value0\_8 = \_S173;



\#line 53

&#x20;   \_S177.value1\_0 = p\_24;



\#line 53

&#x20;   \_S177.value2\_0 = 53.10894012451171875f;



\#line 53

&#x20;   \_S177.value3\_0 = \_S175;



\#line 53

&#x20;   \_S52.value49\_0.value0\_9 = \_S177;





&#x20;   float2 \_S178 = \_S173 + p\_24 \* \_S176.value0\_11.y \* \_S174.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_23 = sumOfValues\_22 + \_S176.value0\_11.x \* \_S174.value0\_2;

&#x20;   float sumOfWeights\_23 = sumOfWeights\_22 + \_S174.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S179 = s\_apply\_lerp\_0(\_S174.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_25 = float2(s\_apply\_sin\_0(30810.005859375f).value0\_4, s\_apply\_cos\_0(30810.005859375f).value0\_3);





&#x20;   float \_S180 = globalParams\_0.time\_0 \* 27.13719367980957031f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S181 = s\_apply\_wavedx\_0(\_S178, p\_25, 62.66854476928710938f, \_S180);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S182;



\#line 53

&#x20;   \_S182.value0\_8 = \_S178;



\#line 53

&#x20;   \_S182.value1\_0 = p\_25;



\#line 53

&#x20;   \_S182.value2\_0 = 62.66854476928710938f;



\#line 53

&#x20;   \_S182.value3\_0 = \_S180;



\#line 53

&#x20;   \_S52.value51\_0.value0\_9 = \_S182;





&#x20;   float2 \_S183 = \_S178 + p\_25 \* \_S181.value0\_11.y \* \_S179.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_24 = sumOfValues\_23 + \_S181.value0\_11.x \* \_S179.value0\_2;

&#x20;   float sumOfWeights\_24 = sumOfWeights\_23 + \_S179.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S184 = s\_apply\_lerp\_0(\_S179.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_26 = float2(s\_apply\_sin\_0(32042.40625f).value0\_4, s\_apply\_cos\_0(32042.40625f).value0\_3);





&#x20;   float \_S185 = globalParams\_0.time\_0 \* 29.03679847717285156f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S186 = s\_apply\_wavedx\_0(\_S183, p\_26, 73.948883056640625f, \_S185);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S187;



\#line 53

&#x20;   \_S187.value0\_8 = \_S183;



\#line 53

&#x20;   \_S187.value1\_0 = p\_26;



\#line 53

&#x20;   \_S187.value2\_0 = 73.948883056640625f;



\#line 53

&#x20;   \_S187.value3\_0 = \_S185;



\#line 53

&#x20;   \_S52.value53\_0.value0\_9 = \_S187;





&#x20;   float2 \_S188 = \_S183 + p\_26 \* \_S186.value0\_11.y \* \_S184.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_25 = sumOfValues\_24 + \_S186.value0\_11.x \* \_S184.value0\_2;

&#x20;   float sumOfWeights\_25 = sumOfWeights\_24 + \_S184.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S189 = s\_apply\_lerp\_0(\_S184.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_27 = float2(s\_apply\_sin\_0(33274.8046875f).value0\_4, s\_apply\_cos\_0(33274.8046875f).value0\_3);





&#x20;   float \_S190 = globalParams\_0.time\_0 \* 31.06937599182128906f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S191 = s\_apply\_wavedx\_0(\_S188, p\_27, 87.25968170166015625f, \_S190);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S192;



\#line 53

&#x20;   \_S192.value0\_8 = \_S188;



\#line 53

&#x20;   \_S192.value1\_0 = p\_27;



\#line 53

&#x20;   \_S192.value2\_0 = 87.25968170166015625f;



\#line 53

&#x20;   \_S192.value3\_0 = \_S190;



\#line 53

&#x20;   \_S52.value55\_0.value0\_9 = \_S192;





&#x20;   float2 \_S193 = \_S188 + p\_27 \* \_S191.value0\_11.y \* \_S189.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_26 = sumOfValues\_25 + \_S191.value0\_11.x \* \_S189.value0\_2;

&#x20;   float sumOfWeights\_26 = sumOfWeights\_25 + \_S189.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S194 = s\_apply\_lerp\_0(\_S189.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_28 = float2(s\_apply\_sin\_0(34507.203125f).value0\_4, s\_apply\_cos\_0(34507.203125f).value0\_3);





&#x20;   float \_S195 = globalParams\_0.time\_0 \* 33.244232177734375f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S196 = s\_apply\_wavedx\_0(\_S193, p\_28, 102.96642303466796875f, \_S195);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S197;



\#line 53

&#x20;   \_S197.value0\_8 = \_S193;



\#line 53

&#x20;   \_S197.value1\_0 = p\_28;



\#line 53

&#x20;   \_S197.value2\_0 = 102.96642303466796875f;



\#line 53

&#x20;   \_S197.value3\_0 = \_S195;



\#line 53

&#x20;   \_S52.value57\_0.value0\_9 = \_S197;





&#x20;   float2 \_S198 = \_S193 + p\_28 \* \_S196.value0\_11.y \* \_S194.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_27 = sumOfValues\_26 + \_S196.value0\_11.x \* \_S194.value0\_2;

&#x20;   float sumOfWeights\_27 = sumOfWeights\_26 + \_S194.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S199 = s\_apply\_lerp\_0(\_S194.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_29 = float2(s\_apply\_sin\_0(35739.6015625f).value0\_4, s\_apply\_cos\_0(35739.6015625f).value0\_3);





&#x20;   float \_S200 = globalParams\_0.time\_0 \* 35.57133102416992188f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S201 = s\_apply\_wavedx\_0(\_S198, p\_29, 121.50037384033203125f, \_S200);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S202;



\#line 53

&#x20;   \_S202.value0\_8 = \_S198;



\#line 53

&#x20;   \_S202.value1\_0 = p\_29;



\#line 53

&#x20;   \_S202.value2\_0 = 121.50037384033203125f;



\#line 53

&#x20;   \_S202.value3\_0 = \_S200;



\#line 53

&#x20;   \_S52.value59\_0.value0\_9 = \_S202;





&#x20;   float2 \_S203 = \_S198 + p\_29 \* \_S201.value0\_11.y \* \_S199.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_28 = sumOfValues\_27 + \_S201.value0\_11.x \* \_S199.value0\_2;

&#x20;   float sumOfWeights\_28 = sumOfWeights\_27 + \_S199.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S204 = s\_apply\_lerp\_0(\_S199.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_30 = float2(s\_apply\_sin\_0(36972.0f).value0\_4, s\_apply\_cos\_0(36972.0f).value0\_3);





&#x20;   float \_S205 = globalParams\_0.time\_0 \* 38.0613250732421875f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S206 = s\_apply\_wavedx\_0(\_S203, p\_30, 143.3704376220703125f, \_S205);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S207;



\#line 53

&#x20;   \_S207.value0\_8 = \_S203;



\#line 53

&#x20;   \_S207.value1\_0 = p\_30;



\#line 53

&#x20;   \_S207.value2\_0 = 143.3704376220703125f;



\#line 53

&#x20;   \_S207.value3\_0 = \_S205;



\#line 53

&#x20;   \_S52.value61\_0.value0\_9 = \_S207;





&#x20;   float2 \_S208 = \_S203 + p\_30 \* \_S206.value0\_11.y \* \_S204.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_29 = sumOfValues\_28 + \_S206.value0\_11.x \* \_S204.value0\_2;

&#x20;   float sumOfWeights\_29 = sumOfWeights\_28 + \_S204.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S209 = s\_apply\_lerp\_0(\_S204.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_31 = float2(s\_apply\_sin\_0(38204.3984375f).value0\_4, s\_apply\_cos\_0(38204.3984375f).value0\_3);





&#x20;   float \_S210 = globalParams\_0.time\_0 \* 40.72562026977539062f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S211 = s\_apply\_wavedx\_0(\_S208, p\_31, 169.1771087646484375f, \_S210);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S212;



\#line 53

&#x20;   \_S212.value0\_8 = \_S208;



\#line 53

&#x20;   \_S212.value1\_0 = p\_31;



\#line 53

&#x20;   \_S212.value2\_0 = 169.1771087646484375f;



\#line 53

&#x20;   \_S212.value3\_0 = \_S210;



\#line 53

&#x20;   \_S52.value63\_0.value0\_9 = \_S212;





&#x20;   float2 \_S213 = \_S208 + p\_31 \* \_S211.value0\_11.y \* \_S209.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_30 = sumOfValues\_29 + \_S211.value0\_11.x \* \_S209.value0\_2;

&#x20;   float sumOfWeights\_30 = sumOfWeights\_29 + \_S209.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S214 = s\_apply\_lerp\_0(\_S209.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_32 = float2(s\_apply\_sin\_0(39436.796875f).value0\_4, s\_apply\_cos\_0(39436.796875f).value0\_3);





&#x20;   float \_S215 = globalParams\_0.time\_0 \* 43.576416015625f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S216 = s\_apply\_wavedx\_0(\_S213, p\_32, 199.6289825439453125f, \_S215);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S217;



\#line 53

&#x20;   \_S217.value0\_8 = \_S213;



\#line 53

&#x20;   \_S217.value1\_0 = p\_32;



\#line 53

&#x20;   \_S217.value2\_0 = 199.6289825439453125f;



\#line 53

&#x20;   \_S217.value3\_0 = \_S215;



\#line 53

&#x20;   \_S52.value65\_0.value0\_9 = \_S217;





&#x20;   float2 \_S218 = \_S213 + p\_32 \* \_S216.value0\_11.y \* \_S214.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_31 = sumOfValues\_30 + \_S216.value0\_11.x \* \_S214.value0\_2;

&#x20;   float sumOfWeights\_31 = sumOfWeights\_30 + \_S214.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S219 = s\_apply\_lerp\_0(\_S214.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_33 = float2(s\_apply\_sin\_0(40669.1953125f).value0\_4, s\_apply\_cos\_0(40669.1953125f).value0\_3);





&#x20;   float \_S220 = globalParams\_0.time\_0 \* 46.62676620483398438f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S221 = s\_apply\_wavedx\_0(\_S218, p\_33, 235.56219482421875f, \_S220);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S222;



\#line 53

&#x20;   \_S222.value0\_8 = \_S218;



\#line 53

&#x20;   \_S222.value1\_0 = p\_33;



\#line 53

&#x20;   \_S222.value2\_0 = 235.56219482421875f;



\#line 53

&#x20;   \_S222.value3\_0 = \_S220;



\#line 53

&#x20;   \_S52.value67\_0.value0\_9 = \_S222;





&#x20;   float2 \_S223 = \_S218 + p\_33 \* \_S221.value0\_11.y \* \_S219.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_32 = sumOfValues\_31 + \_S221.value0\_11.x \* \_S219.value0\_2;

&#x20;   float sumOfWeights\_32 = sumOfWeights\_31 + \_S219.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S224 = s\_apply\_lerp\_0(\_S219.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_34 = float2(s\_apply\_sin\_0(41901.59375f).value0\_4, s\_apply\_cos\_0(41901.59375f).value0\_3);





&#x20;   float \_S225 = globalParams\_0.time\_0 \* 49.89064407348632812f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S226 = s\_apply\_wavedx\_0(\_S223, p\_34, 277.96337890625f, \_S225);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S227;



\#line 53

&#x20;   \_S227.value0\_8 = \_S223;



\#line 53

&#x20;   \_S227.value1\_0 = p\_34;



\#line 53

&#x20;   \_S227.value2\_0 = 277.96337890625f;



\#line 53

&#x20;   \_S227.value3\_0 = \_S225;



\#line 53

&#x20;   \_S52.value69\_0.value0\_9 = \_S227;





&#x20;   float2 \_S228 = \_S223 + p\_34 \* \_S226.value0\_11.y \* \_S224.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_33 = sumOfValues\_32 + \_S226.value0\_11.x \* \_S224.value0\_2;

&#x20;   float sumOfWeights\_33 = sumOfWeights\_32 + \_S224.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S229 = s\_apply\_lerp\_0(\_S224.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_35 = float2(s\_apply\_sin\_0(43133.9921875f).value0\_4, s\_apply\_cos\_0(43133.9921875f).value0\_3);





&#x20;   float \_S230 = globalParams\_0.time\_0 \* 53.38299179077148438f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S231 = s\_apply\_wavedx\_0(\_S228, p\_35, 327.99676513671875f, \_S230);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S232;



\#line 53

&#x20;   \_S232.value0\_8 = \_S228;



\#line 53

&#x20;   \_S232.value1\_0 = p\_35;



\#line 53

&#x20;   \_S232.value2\_0 = 327.99676513671875f;



\#line 53

&#x20;   \_S232.value3\_0 = \_S230;



\#line 53

&#x20;   \_S52.value71\_0.value0\_9 = \_S232;





&#x20;   float2 \_S233 = \_S228 + p\_35 \* \_S231.value0\_11.y \* \_S229.value0\_2 \* 0.37999999523162842f;





&#x20;   float sumOfValues\_34 = sumOfValues\_33 + \_S231.value0\_11.x \* \_S229.value0\_2;

&#x20;   float sumOfWeights\_34 = sumOfWeights\_33 + \_S229.value0\_2;



\#line 60

&#x20;   Tuple\_2 \_S234 = s\_apply\_lerp\_0(\_S229.value0\_2, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_36 = float2(s\_apply\_sin\_0(44366.390625f).value0\_4, s\_apply\_cos\_0(44366.390625f).value0\_3);





&#x20;   float \_S235 = globalParams\_0.time\_0 \* 57.11980438232421875f + \_S53;



\#line 53

&#x20;   Tuple\_7 \_S236 = s\_apply\_wavedx\_0(\_S233, p\_36, 387.036163330078125f, \_S235);



\#line 53

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_wavedx\_0 \_S237;



\#line 53

&#x20;   \_S237.value0\_8 = \_S233;



\#line 53

&#x20;   \_S237.value1\_0 = p\_36;



\#line 53

&#x20;   \_S237.value2\_0 = 387.036163330078125f;



\#line 53

&#x20;   \_S237.value3\_0 = \_S235;



\#line 53

&#x20;   \_S52.value73\_0.value0\_9 = \_S237;



\#line 53

&#x20;   Tuple\_6 \_S238;



\#line 53

&#x20;   \_S238.value0\_10 = (sumOfValues\_34 + \_S236.value0\_11.x \* \_S234.value0\_2) / (sumOfWeights\_34 + \_S234.value0\_2);



\#line 53

&#x20;   \_S238.value1\_2 = \_S52;



\#line 53

&#x20;   return \_S238;

}





\#line 53

struct s\_paramCtx\_s\_bwdCallableCtx\_getwaves\_0

{

&#x20;   float2 value0\_12;

};





\#line 53

struct s\_bwdCallableCtx\_getwaves\_0

{

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_getwaves\_0 value0\_13;

&#x20;   s\_minCtx\_s\_bwdCallableCtx\_getwaves\_0 value1\_3;

};





\#line 53

void s\_bwdProp\_wavedx\_0(s\_bwdCallableCtx\_wavedx\_0 \_S239, out float2 \_S240, out float2 \_S241, out float \_S242, out float \_S243, float2 \_S244)

{



\#line 53

&#x20;   Tuple\_1 \_S245 = s\_apply\_dot\_0(\_S239.value0\_9.value1\_0, \_S239.value0\_9.value0\_8);



\#line 30

&#x20;   s\_bwdCallableCtx\_dot\_0 \_S246;



\#line 30

&#x20;   \_S246.\_S9 = \_S239.value0\_9.value1\_0;



\#line 30

&#x20;   \_S246.\_S10 = \_S239.value0\_9.value0\_8;



\#line 30

&#x20;   float x\_7 = \_S245.value0\_1 \* \_S239.value0\_9.value2\_0 + \_S239.value0\_9.value3\_0;



\#line 30

&#x20;   Tuple\_4 \_S247 = s\_apply\_sin\_0(x\_7);

&#x20;   s\_bwdCallableCtx\_sin\_0 \_S248;



\#line 31

&#x20;   \_S248.\_S19 = x\_7;



\#line 31

&#x20;   float \_S249 = \_S247.value0\_4 - 1.0f;



\#line 31

&#x20;   Tuple\_0 \_S250 = s\_apply\_exp\_0(\_S249);



\#line 31

&#x20;   s\_bwdCallableCtx\_exp\_0 \_S251;



\#line 31

&#x20;   \_S251.\_S5 = \_S249;



\#line 31

&#x20;   Tuple\_3 \_S252 = s\_apply\_cos\_0(x\_7);

&#x20;   s\_bwdCallableCtx\_cos\_0 \_S253;



\#line 32

&#x20;   \_S253.\_S15 = x\_7;

&#x20;   float s\_diff\_dx\_T\_0 = - \_S244\[int(1)];



\#line 32

&#x20;   float \_S254 = \_S250.value0\_0 \* s\_diff\_dx\_T\_0;



\#line 32

&#x20;   float \_S255 = \_S252.value0\_3 \* s\_diff\_dx\_T\_0;



\#line 32

&#x20;   float \_S256 = 0.0f;



\#line 32

&#x20;   s\_bwdProp\_cos\_0(\_S253, \_S256, \_S254);



\#line 31

&#x20;   float \_S257 = \_S244\[int(0)] + \_S255;



\#line 31

&#x20;   float \_S258 = 0.0f;



\#line 31

&#x20;   s\_bwdProp\_exp\_0(\_S251, \_S258, \_S257);



\#line 31

&#x20;   float \_S259 = 0.0f;



\#line 31

&#x20;   s\_bwdProp\_sin\_0(\_S248, \_S259, \_S258);



\#line 30

&#x20;   float \_S260 = \_S256 + \_S259;



\#line 30

&#x20;   float \_S261 = \_S245.value0\_1 \* \_S260;



\#line 30

&#x20;   float \_S262 = \_S239.value0\_9.value2\_0 \* \_S260;



\#line 30

&#x20;   float2 \_S263 = (float2)0.0f;



\#line 30

&#x20;   float2 \_S264 = \_S263;



\#line 30

&#x20;   float2 \_S265 = \_S263;



\#line 30

&#x20;   s\_bwdProp\_dot\_0(\_S246, \_S264, \_S265, \_S262);



\#line 30

&#x20;   \_S240 = \_S265;



\#line 30

&#x20;   \_S241 = \_S264;



\#line 30

&#x20;   \_S242 = \_S261;



\#line 30

&#x20;   \_S243 = \_S260;



\#line 30

&#x20;   return;

}





\#line 56

void s\_bwdProp\_getwaves\_0(s\_bwdCallableCtx\_getwaves\_0 \_S266, out float2 \_S267, float \_S268)

{



\#line 40

&#x20;   s\_bwdCallableCtx\_length\_0 \_S269;



\#line 40

&#x20;   \_S269.\_S23 = \_S266.value0\_13.value0\_12;



\#line 50

&#x20;   float2 p\_37 = float2(s\_apply\_sin\_0(0.0f).value0\_4, s\_apply\_cos\_0(0.0f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S270 = s\_apply\_lerp\_0(1.0f, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S271 = (float2)\_S270.value0\_2;



\#line 50

&#x20;   float2 p\_38 = float2(s\_apply\_sin\_0(1232.39990234375f).value0\_4, s\_apply\_cos\_0(1232.39990234375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S272 = s\_apply\_lerp\_0(\_S270.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S273 = (float2)\_S272.value0\_2;



\#line 50

&#x20;   float2 p\_39 = float2(s\_apply\_sin\_0(2464.7998046875f).value0\_4, s\_apply\_cos\_0(2464.7998046875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S274 = s\_apply\_lerp\_0(\_S272.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S275 = (float2)\_S274.value0\_2;



\#line 50

&#x20;   float2 p\_40 = float2(s\_apply\_sin\_0(3697.19970703125f).value0\_4, s\_apply\_cos\_0(3697.19970703125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S276 = s\_apply\_lerp\_0(\_S274.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S277 = (float2)\_S276.value0\_2;



\#line 50

&#x20;   float2 p\_41 = float2(s\_apply\_sin\_0(4929.599609375f).value0\_4, s\_apply\_cos\_0(4929.599609375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S278 = s\_apply\_lerp\_0(\_S276.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S279 = (float2)\_S278.value0\_2;



\#line 50

&#x20;   float2 p\_42 = float2(s\_apply\_sin\_0(6161.99951171875f).value0\_4, s\_apply\_cos\_0(6161.99951171875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S280 = s\_apply\_lerp\_0(\_S278.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S281 = (float2)\_S280.value0\_2;



\#line 50

&#x20;   float2 p\_43 = float2(s\_apply\_sin\_0(7394.3994140625f).value0\_4, s\_apply\_cos\_0(7394.3994140625f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S282 = s\_apply\_lerp\_0(\_S280.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S283 = (float2)\_S282.value0\_2;



\#line 50

&#x20;   float2 p\_44 = float2(s\_apply\_sin\_0(8626.798828125f).value0\_4, s\_apply\_cos\_0(8626.798828125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S284 = s\_apply\_lerp\_0(\_S282.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S285 = (float2)\_S284.value0\_2;



\#line 50

&#x20;   float2 p\_45 = float2(s\_apply\_sin\_0(9859.19921875f).value0\_4, s\_apply\_cos\_0(9859.19921875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S286 = s\_apply\_lerp\_0(\_S284.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S287 = (float2)\_S286.value0\_2;



\#line 50

&#x20;   float2 p\_46 = float2(s\_apply\_sin\_0(11091.599609375f).value0\_4, s\_apply\_cos\_0(11091.599609375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S288 = s\_apply\_lerp\_0(\_S286.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S289 = (float2)\_S288.value0\_2;



\#line 50

&#x20;   float2 p\_47 = float2(s\_apply\_sin\_0(12324.0f).value0\_4, s\_apply\_cos\_0(12324.0f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S290 = s\_apply\_lerp\_0(\_S288.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S291 = (float2)\_S290.value0\_2;



\#line 50

&#x20;   float2 p\_48 = float2(s\_apply\_sin\_0(13556.400390625f).value0\_4, s\_apply\_cos\_0(13556.400390625f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S292 = s\_apply\_lerp\_0(\_S290.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S293 = (float2)\_S292.value0\_2;



\#line 50

&#x20;   float2 p\_49 = float2(s\_apply\_sin\_0(14788.80078125f).value0\_4, s\_apply\_cos\_0(14788.80078125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S294 = s\_apply\_lerp\_0(\_S292.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S295 = (float2)\_S294.value0\_2;



\#line 50

&#x20;   float2 p\_50 = float2(s\_apply\_sin\_0(16021.201171875f).value0\_4, s\_apply\_cos\_0(16021.201171875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S296 = s\_apply\_lerp\_0(\_S294.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S297 = (float2)\_S296.value0\_2;



\#line 50

&#x20;   float2 p\_51 = float2(s\_apply\_sin\_0(17253.6015625f).value0\_4, s\_apply\_cos\_0(17253.6015625f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S298 = s\_apply\_lerp\_0(\_S296.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S299 = (float2)\_S298.value0\_2;



\#line 50

&#x20;   float2 p\_52 = float2(s\_apply\_sin\_0(18486.001953125f).value0\_4, s\_apply\_cos\_0(18486.001953125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S300 = s\_apply\_lerp\_0(\_S298.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S301 = (float2)\_S300.value0\_2;



\#line 50

&#x20;   float2 p\_53 = float2(s\_apply\_sin\_0(19718.40234375f).value0\_4, s\_apply\_cos\_0(19718.40234375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S302 = s\_apply\_lerp\_0(\_S300.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S303 = (float2)\_S302.value0\_2;



\#line 50

&#x20;   float2 p\_54 = float2(s\_apply\_sin\_0(20950.802734375f).value0\_4, s\_apply\_cos\_0(20950.802734375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S304 = s\_apply\_lerp\_0(\_S302.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S305 = (float2)\_S304.value0\_2;



\#line 50

&#x20;   float2 p\_55 = float2(s\_apply\_sin\_0(22183.203125f).value0\_4, s\_apply\_cos\_0(22183.203125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S306 = s\_apply\_lerp\_0(\_S304.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S307 = (float2)\_S306.value0\_2;



\#line 50

&#x20;   float2 p\_56 = float2(s\_apply\_sin\_0(23415.603515625f).value0\_4, s\_apply\_cos\_0(23415.603515625f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S308 = s\_apply\_lerp\_0(\_S306.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S309 = (float2)\_S308.value0\_2;



\#line 50

&#x20;   float2 p\_57 = float2(s\_apply\_sin\_0(24648.00390625f).value0\_4, s\_apply\_cos\_0(24648.00390625f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S310 = s\_apply\_lerp\_0(\_S308.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S311 = (float2)\_S310.value0\_2;



\#line 50

&#x20;   float2 p\_58 = float2(s\_apply\_sin\_0(25880.404296875f).value0\_4, s\_apply\_cos\_0(25880.404296875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S312 = s\_apply\_lerp\_0(\_S310.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S313 = (float2)\_S312.value0\_2;



\#line 50

&#x20;   float2 p\_59 = float2(s\_apply\_sin\_0(27112.8046875f).value0\_4, s\_apply\_cos\_0(27112.8046875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S314 = s\_apply\_lerp\_0(\_S312.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S315 = (float2)\_S314.value0\_2;



\#line 50

&#x20;   float2 p\_60 = float2(s\_apply\_sin\_0(28345.205078125f).value0\_4, s\_apply\_cos\_0(28345.205078125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S316 = s\_apply\_lerp\_0(\_S314.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S317 = (float2)\_S316.value0\_2;



\#line 50

&#x20;   float2 p\_61 = float2(s\_apply\_sin\_0(29577.60546875f).value0\_4, s\_apply\_cos\_0(29577.60546875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S318 = s\_apply\_lerp\_0(\_S316.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S319 = (float2)\_S318.value0\_2;



\#line 50

&#x20;   float2 p\_62 = float2(s\_apply\_sin\_0(30810.005859375f).value0\_4, s\_apply\_cos\_0(30810.005859375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S320 = s\_apply\_lerp\_0(\_S318.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S321 = (float2)\_S320.value0\_2;



\#line 50

&#x20;   float2 p\_63 = float2(s\_apply\_sin\_0(32042.40625f).value0\_4, s\_apply\_cos\_0(32042.40625f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S322 = s\_apply\_lerp\_0(\_S320.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S323 = (float2)\_S322.value0\_2;



\#line 50

&#x20;   float2 p\_64 = float2(s\_apply\_sin\_0(33274.8046875f).value0\_4, s\_apply\_cos\_0(33274.8046875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S324 = s\_apply\_lerp\_0(\_S322.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S325 = (float2)\_S324.value0\_2;



\#line 50

&#x20;   float2 p\_65 = float2(s\_apply\_sin\_0(34507.203125f).value0\_4, s\_apply\_cos\_0(34507.203125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S326 = s\_apply\_lerp\_0(\_S324.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S327 = (float2)\_S326.value0\_2;



\#line 50

&#x20;   float2 p\_66 = float2(s\_apply\_sin\_0(35739.6015625f).value0\_4, s\_apply\_cos\_0(35739.6015625f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S328 = s\_apply\_lerp\_0(\_S326.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S329 = (float2)\_S328.value0\_2;



\#line 50

&#x20;   float2 p\_67 = float2(s\_apply\_sin\_0(36972.0f).value0\_4, s\_apply\_cos\_0(36972.0f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S330 = s\_apply\_lerp\_0(\_S328.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S331 = (float2)\_S330.value0\_2;



\#line 50

&#x20;   float2 p\_68 = float2(s\_apply\_sin\_0(38204.3984375f).value0\_4, s\_apply\_cos\_0(38204.3984375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S332 = s\_apply\_lerp\_0(\_S330.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S333 = (float2)\_S332.value0\_2;



\#line 50

&#x20;   float2 p\_69 = float2(s\_apply\_sin\_0(39436.796875f).value0\_4, s\_apply\_cos\_0(39436.796875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S334 = s\_apply\_lerp\_0(\_S332.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S335 = (float2)\_S334.value0\_2;



\#line 50

&#x20;   float2 p\_70 = float2(s\_apply\_sin\_0(40669.1953125f).value0\_4, s\_apply\_cos\_0(40669.1953125f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S336 = s\_apply\_lerp\_0(\_S334.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S337 = (float2)\_S336.value0\_2;



\#line 50

&#x20;   float2 p\_71 = float2(s\_apply\_sin\_0(41901.59375f).value0\_4, s\_apply\_cos\_0(41901.59375f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S338 = s\_apply\_lerp\_0(\_S336.value0\_2, 0.0f, 0.20000000298023224f);



\#line 56

&#x20;   float2 \_S339 = (float2)\_S338.value0\_2;



\#line 50

&#x20;   float2 p\_72 = float2(s\_apply\_sin\_0(43133.9921875f).value0\_4, s\_apply\_cos\_0(43133.9921875f).value0\_3);



\#line 50

&#x20;   Tuple\_2 \_S340 = s\_apply\_lerp\_0(\_S338.value0\_2, 0.0f, 0.20000000298023224f);



\#line 60

&#x20;   float sumOfWeights\_35 = 1.0f + \_S270.value0\_2 + \_S272.value0\_2 + \_S274.value0\_2 + \_S276.value0\_2 + \_S278.value0\_2 + \_S280.value0\_2 + \_S282.value0\_2 + \_S284.value0\_2 + \_S286.value0\_2 + \_S288.value0\_2 + \_S290.value0\_2 + \_S292.value0\_2 + \_S294.value0\_2 + \_S296.value0\_2 + \_S298.value0\_2 + \_S300.value0\_2 + \_S302.value0\_2 + \_S304.value0\_2 + \_S306.value0\_2 + \_S308.value0\_2 + \_S310.value0\_2 + \_S312.value0\_2 + \_S314.value0\_2 + \_S316.value0\_2 + \_S318.value0\_2 + \_S320.value0\_2 + \_S322.value0\_2 + \_S324.value0\_2 + \_S326.value0\_2 + \_S328.value0\_2 + \_S330.value0\_2 + \_S332.value0\_2 + \_S334.value0\_2 + \_S336.value0\_2 + \_S338.value0\_2 + \_S340.value0\_2;



\#line 71

&#x20;   float s\_diff\_sumOfValues\_T\_0 = sumOfWeights\_35 \* (\_S268 / (sumOfWeights\_35 \* sumOfWeights\_35));



\#line 53

&#x20;   float2 \_S341 = float2(\_S340.value0\_2 \* s\_diff\_sumOfValues\_T\_0, 0.0f);



\#line 53

&#x20;   float2 \_S342 = (float2)0.0f;



\#line 53

&#x20;   float2 \_S343 = \_S342;



\#line 53

&#x20;   float2 \_S344 = \_S342;



\#line 53

&#x20;   float \_S345 = 0.0f;



\#line 53

&#x20;   float \_S346 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value73\_0, \_S343, \_S344, \_S345, \_S346, \_S341);





&#x20;   float2 \_S347 = p\_72 \* (\_S339 \* ((float2)0.37999999523162842f \* \_S343));



\#line 53

&#x20;   float2 \_S348 = float2(\_S338.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S347\[int(0)] + \_S347\[int(1)]);



\#line 53

&#x20;   float2 \_S349 = \_S342;



\#line 53

&#x20;   float2 \_S350 = \_S342;



\#line 53

&#x20;   float \_S351 = 0.0f;



\#line 53

&#x20;   float \_S352 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value71\_0, \_S349, \_S350, \_S351, \_S352, \_S348);





&#x20;   float2 \_S353 = \_S343 + \_S349;



\#line 56

&#x20;   float2 \_S354 = p\_71 \* (\_S337 \* ((float2)0.37999999523162842f \* \_S353));



\#line 53

&#x20;   float2 \_S355 = float2(\_S336.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S354\[int(0)] + \_S354\[int(1)]);



\#line 53

&#x20;   float2 \_S356 = \_S342;



\#line 53

&#x20;   float2 \_S357 = \_S342;



\#line 53

&#x20;   float \_S358 = 0.0f;



\#line 53

&#x20;   float \_S359 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value69\_0, \_S356, \_S357, \_S358, \_S359, \_S355);





&#x20;   float2 \_S360 = \_S353 + \_S356;



\#line 56

&#x20;   float2 \_S361 = p\_70 \* (\_S335 \* ((float2)0.37999999523162842f \* \_S360));



\#line 53

&#x20;   float2 \_S362 = float2(\_S334.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S361\[int(0)] + \_S361\[int(1)]);



\#line 53

&#x20;   float2 \_S363 = \_S342;



\#line 53

&#x20;   float2 \_S364 = \_S342;



\#line 53

&#x20;   float \_S365 = 0.0f;



\#line 53

&#x20;   float \_S366 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value67\_0, \_S363, \_S364, \_S365, \_S366, \_S362);





&#x20;   float2 \_S367 = \_S360 + \_S363;



\#line 56

&#x20;   float2 \_S368 = p\_69 \* (\_S333 \* ((float2)0.37999999523162842f \* \_S367));



\#line 53

&#x20;   float2 \_S369 = float2(\_S332.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S368\[int(0)] + \_S368\[int(1)]);



\#line 53

&#x20;   float2 \_S370 = \_S342;



\#line 53

&#x20;   float2 \_S371 = \_S342;



\#line 53

&#x20;   float \_S372 = 0.0f;



\#line 53

&#x20;   float \_S373 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value65\_0, \_S370, \_S371, \_S372, \_S373, \_S369);





&#x20;   float2 \_S374 = \_S367 + \_S370;



\#line 56

&#x20;   float2 \_S375 = p\_68 \* (\_S331 \* ((float2)0.37999999523162842f \* \_S374));



\#line 53

&#x20;   float2 \_S376 = float2(\_S330.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S375\[int(0)] + \_S375\[int(1)]);



\#line 53

&#x20;   float2 \_S377 = \_S342;



\#line 53

&#x20;   float2 \_S378 = \_S342;



\#line 53

&#x20;   float \_S379 = 0.0f;



\#line 53

&#x20;   float \_S380 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value63\_0, \_S377, \_S378, \_S379, \_S380, \_S376);





&#x20;   float2 \_S381 = \_S374 + \_S377;



\#line 56

&#x20;   float2 \_S382 = p\_67 \* (\_S329 \* ((float2)0.37999999523162842f \* \_S381));



\#line 53

&#x20;   float2 \_S383 = float2(\_S328.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S382\[int(0)] + \_S382\[int(1)]);



\#line 53

&#x20;   float2 \_S384 = \_S342;



\#line 53

&#x20;   float2 \_S385 = \_S342;



\#line 53

&#x20;   float \_S386 = 0.0f;



\#line 53

&#x20;   float \_S387 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value61\_0, \_S384, \_S385, \_S386, \_S387, \_S383);





&#x20;   float2 \_S388 = \_S381 + \_S384;



\#line 56

&#x20;   float2 \_S389 = p\_66 \* (\_S327 \* ((float2)0.37999999523162842f \* \_S388));



\#line 53

&#x20;   float2 \_S390 = float2(\_S326.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S389\[int(0)] + \_S389\[int(1)]);



\#line 53

&#x20;   float2 \_S391 = \_S342;



\#line 53

&#x20;   float2 \_S392 = \_S342;



\#line 53

&#x20;   float \_S393 = 0.0f;



\#line 53

&#x20;   float \_S394 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value59\_0, \_S391, \_S392, \_S393, \_S394, \_S390);





&#x20;   float2 \_S395 = \_S388 + \_S391;



\#line 56

&#x20;   float2 \_S396 = p\_65 \* (\_S325 \* ((float2)0.37999999523162842f \* \_S395));



\#line 53

&#x20;   float2 \_S397 = float2(\_S324.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S396\[int(0)] + \_S396\[int(1)]);



\#line 53

&#x20;   float2 \_S398 = \_S342;



\#line 53

&#x20;   float2 \_S399 = \_S342;



\#line 53

&#x20;   float \_S400 = 0.0f;



\#line 53

&#x20;   float \_S401 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value57\_0, \_S398, \_S399, \_S400, \_S401, \_S397);





&#x20;   float2 \_S402 = \_S395 + \_S398;



\#line 56

&#x20;   float2 \_S403 = p\_64 \* (\_S323 \* ((float2)0.37999999523162842f \* \_S402));



\#line 53

&#x20;   float2 \_S404 = float2(\_S322.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S403\[int(0)] + \_S403\[int(1)]);



\#line 53

&#x20;   float2 \_S405 = \_S342;



\#line 53

&#x20;   float2 \_S406 = \_S342;



\#line 53

&#x20;   float \_S407 = 0.0f;



\#line 53

&#x20;   float \_S408 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value55\_0, \_S405, \_S406, \_S407, \_S408, \_S404);





&#x20;   float2 \_S409 = \_S402 + \_S405;



\#line 56

&#x20;   float2 \_S410 = p\_63 \* (\_S321 \* ((float2)0.37999999523162842f \* \_S409));



\#line 53

&#x20;   float2 \_S411 = float2(\_S320.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S410\[int(0)] + \_S410\[int(1)]);



\#line 53

&#x20;   float2 \_S412 = \_S342;



\#line 53

&#x20;   float2 \_S413 = \_S342;



\#line 53

&#x20;   float \_S414 = 0.0f;



\#line 53

&#x20;   float \_S415 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value53\_0, \_S412, \_S413, \_S414, \_S415, \_S411);





&#x20;   float2 \_S416 = \_S409 + \_S412;



\#line 56

&#x20;   float2 \_S417 = p\_62 \* (\_S319 \* ((float2)0.37999999523162842f \* \_S416));



\#line 53

&#x20;   float2 \_S418 = float2(\_S318.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S417\[int(0)] + \_S417\[int(1)]);



\#line 53

&#x20;   float2 \_S419 = \_S342;



\#line 53

&#x20;   float2 \_S420 = \_S342;



\#line 53

&#x20;   float \_S421 = 0.0f;



\#line 53

&#x20;   float \_S422 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value51\_0, \_S419, \_S420, \_S421, \_S422, \_S418);





&#x20;   float2 \_S423 = \_S416 + \_S419;



\#line 56

&#x20;   float2 \_S424 = p\_61 \* (\_S317 \* ((float2)0.37999999523162842f \* \_S423));



\#line 53

&#x20;   float2 \_S425 = float2(\_S316.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S424\[int(0)] + \_S424\[int(1)]);



\#line 53

&#x20;   float2 \_S426 = \_S342;



\#line 53

&#x20;   float2 \_S427 = \_S342;



\#line 53

&#x20;   float \_S428 = 0.0f;



\#line 53

&#x20;   float \_S429 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value49\_0, \_S426, \_S427, \_S428, \_S429, \_S425);





&#x20;   float2 \_S430 = \_S423 + \_S426;



\#line 56

&#x20;   float2 \_S431 = p\_60 \* (\_S315 \* ((float2)0.37999999523162842f \* \_S430));



\#line 53

&#x20;   float2 \_S432 = float2(\_S314.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S431\[int(0)] + \_S431\[int(1)]);



\#line 53

&#x20;   float2 \_S433 = \_S342;



\#line 53

&#x20;   float2 \_S434 = \_S342;



\#line 53

&#x20;   float \_S435 = 0.0f;



\#line 53

&#x20;   float \_S436 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value47\_0, \_S433, \_S434, \_S435, \_S436, \_S432);





&#x20;   float2 \_S437 = \_S430 + \_S433;



\#line 56

&#x20;   float2 \_S438 = p\_59 \* (\_S313 \* ((float2)0.37999999523162842f \* \_S437));



\#line 53

&#x20;   float2 \_S439 = float2(\_S312.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S438\[int(0)] + \_S438\[int(1)]);



\#line 53

&#x20;   float2 \_S440 = \_S342;



\#line 53

&#x20;   float2 \_S441 = \_S342;



\#line 53

&#x20;   float \_S442 = 0.0f;



\#line 53

&#x20;   float \_S443 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value45\_0, \_S440, \_S441, \_S442, \_S443, \_S439);





&#x20;   float2 \_S444 = \_S437 + \_S440;



\#line 56

&#x20;   float2 \_S445 = p\_58 \* (\_S311 \* ((float2)0.37999999523162842f \* \_S444));



\#line 53

&#x20;   float2 \_S446 = float2(\_S310.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S445\[int(0)] + \_S445\[int(1)]);



\#line 53

&#x20;   float2 \_S447 = \_S342;



\#line 53

&#x20;   float2 \_S448 = \_S342;



\#line 53

&#x20;   float \_S449 = 0.0f;



\#line 53

&#x20;   float \_S450 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value43\_0, \_S447, \_S448, \_S449, \_S450, \_S446);





&#x20;   float2 \_S451 = \_S444 + \_S447;



\#line 56

&#x20;   float2 \_S452 = p\_57 \* (\_S309 \* ((float2)0.37999999523162842f \* \_S451));



\#line 53

&#x20;   float2 \_S453 = float2(\_S308.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S452\[int(0)] + \_S452\[int(1)]);



\#line 53

&#x20;   float2 \_S454 = \_S342;



\#line 53

&#x20;   float2 \_S455 = \_S342;



\#line 53

&#x20;   float \_S456 = 0.0f;



\#line 53

&#x20;   float \_S457 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value41\_0, \_S454, \_S455, \_S456, \_S457, \_S453);





&#x20;   float2 \_S458 = \_S451 + \_S454;



\#line 56

&#x20;   float2 \_S459 = p\_56 \* (\_S307 \* ((float2)0.37999999523162842f \* \_S458));



\#line 53

&#x20;   float2 \_S460 = float2(\_S306.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S459\[int(0)] + \_S459\[int(1)]);



\#line 53

&#x20;   float2 \_S461 = \_S342;



\#line 53

&#x20;   float2 \_S462 = \_S342;



\#line 53

&#x20;   float \_S463 = 0.0f;



\#line 53

&#x20;   float \_S464 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value39\_0, \_S461, \_S462, \_S463, \_S464, \_S460);





&#x20;   float2 \_S465 = \_S458 + \_S461;



\#line 56

&#x20;   float2 \_S466 = p\_55 \* (\_S305 \* ((float2)0.37999999523162842f \* \_S465));



\#line 53

&#x20;   float2 \_S467 = float2(\_S304.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S466\[int(0)] + \_S466\[int(1)]);



\#line 53

&#x20;   float2 \_S468 = \_S342;



\#line 53

&#x20;   float2 \_S469 = \_S342;



\#line 53

&#x20;   float \_S470 = 0.0f;



\#line 53

&#x20;   float \_S471 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value37\_0, \_S468, \_S469, \_S470, \_S471, \_S467);





&#x20;   float2 \_S472 = \_S465 + \_S468;



\#line 56

&#x20;   float2 \_S473 = p\_54 \* (\_S303 \* ((float2)0.37999999523162842f \* \_S472));



\#line 53

&#x20;   float2 \_S474 = float2(\_S302.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S473\[int(0)] + \_S473\[int(1)]);



\#line 53

&#x20;   float2 \_S475 = \_S342;



\#line 53

&#x20;   float2 \_S476 = \_S342;



\#line 53

&#x20;   float \_S477 = 0.0f;



\#line 53

&#x20;   float \_S478 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value35\_0, \_S475, \_S476, \_S477, \_S478, \_S474);





&#x20;   float2 \_S479 = \_S472 + \_S475;



\#line 56

&#x20;   float2 \_S480 = p\_53 \* (\_S301 \* ((float2)0.37999999523162842f \* \_S479));



\#line 53

&#x20;   float2 \_S481 = float2(\_S300.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S480\[int(0)] + \_S480\[int(1)]);



\#line 53

&#x20;   float2 \_S482 = \_S342;



\#line 53

&#x20;   float2 \_S483 = \_S342;



\#line 53

&#x20;   float \_S484 = 0.0f;



\#line 53

&#x20;   float \_S485 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value33\_0, \_S482, \_S483, \_S484, \_S485, \_S481);





&#x20;   float2 \_S486 = \_S479 + \_S482;



\#line 56

&#x20;   float2 \_S487 = p\_52 \* (\_S299 \* ((float2)0.37999999523162842f \* \_S486));



\#line 53

&#x20;   float2 \_S488 = float2(\_S298.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S487\[int(0)] + \_S487\[int(1)]);



\#line 53

&#x20;   float2 \_S489 = \_S342;



\#line 53

&#x20;   float2 \_S490 = \_S342;



\#line 53

&#x20;   float \_S491 = 0.0f;



\#line 53

&#x20;   float \_S492 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value31\_0, \_S489, \_S490, \_S491, \_S492, \_S488);





&#x20;   float2 \_S493 = \_S486 + \_S489;



\#line 56

&#x20;   float2 \_S494 = p\_51 \* (\_S297 \* ((float2)0.37999999523162842f \* \_S493));



\#line 53

&#x20;   float2 \_S495 = float2(\_S296.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S494\[int(0)] + \_S494\[int(1)]);



\#line 53

&#x20;   float2 \_S496 = \_S342;



\#line 53

&#x20;   float2 \_S497 = \_S342;



\#line 53

&#x20;   float \_S498 = 0.0f;



\#line 53

&#x20;   float \_S499 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value29\_0, \_S496, \_S497, \_S498, \_S499, \_S495);





&#x20;   float2 \_S500 = \_S493 + \_S496;



\#line 56

&#x20;   float2 \_S501 = p\_50 \* (\_S295 \* ((float2)0.37999999523162842f \* \_S500));



\#line 53

&#x20;   float2 \_S502 = float2(\_S294.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S501\[int(0)] + \_S501\[int(1)]);



\#line 53

&#x20;   float2 \_S503 = \_S342;



\#line 53

&#x20;   float2 \_S504 = \_S342;



\#line 53

&#x20;   float \_S505 = 0.0f;



\#line 53

&#x20;   float \_S506 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value27\_0, \_S503, \_S504, \_S505, \_S506, \_S502);





&#x20;   float2 \_S507 = \_S500 + \_S503;



\#line 56

&#x20;   float2 \_S508 = p\_49 \* (\_S293 \* ((float2)0.37999999523162842f \* \_S507));



\#line 53

&#x20;   float2 \_S509 = float2(\_S292.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S508\[int(0)] + \_S508\[int(1)]);



\#line 53

&#x20;   float2 \_S510 = \_S342;



\#line 53

&#x20;   float2 \_S511 = \_S342;



\#line 53

&#x20;   float \_S512 = 0.0f;



\#line 53

&#x20;   float \_S513 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value25\_0, \_S510, \_S511, \_S512, \_S513, \_S509);





&#x20;   float2 \_S514 = \_S507 + \_S510;



\#line 56

&#x20;   float2 \_S515 = p\_48 \* (\_S291 \* ((float2)0.37999999523162842f \* \_S514));



\#line 53

&#x20;   float2 \_S516 = float2(\_S290.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S515\[int(0)] + \_S515\[int(1)]);



\#line 53

&#x20;   float2 \_S517 = \_S342;



\#line 53

&#x20;   float2 \_S518 = \_S342;



\#line 53

&#x20;   float \_S519 = 0.0f;



\#line 53

&#x20;   float \_S520 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value23\_0, \_S517, \_S518, \_S519, \_S520, \_S516);





&#x20;   float2 \_S521 = \_S514 + \_S517;



\#line 56

&#x20;   float2 \_S522 = p\_47 \* (\_S289 \* ((float2)0.37999999523162842f \* \_S521));



\#line 53

&#x20;   float2 \_S523 = float2(\_S288.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S522\[int(0)] + \_S522\[int(1)]);



\#line 53

&#x20;   float2 \_S524 = \_S342;



\#line 53

&#x20;   float2 \_S525 = \_S342;



\#line 53

&#x20;   float \_S526 = 0.0f;



\#line 53

&#x20;   float \_S527 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value21\_0, \_S524, \_S525, \_S526, \_S527, \_S523);





&#x20;   float2 \_S528 = \_S521 + \_S524;



\#line 56

&#x20;   float2 \_S529 = p\_46 \* (\_S287 \* ((float2)0.37999999523162842f \* \_S528));



\#line 53

&#x20;   float2 \_S530 = float2(\_S286.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S529\[int(0)] + \_S529\[int(1)]);



\#line 53

&#x20;   float2 \_S531 = \_S342;



\#line 53

&#x20;   float2 \_S532 = \_S342;



\#line 53

&#x20;   float \_S533 = 0.0f;



\#line 53

&#x20;   float \_S534 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value19\_0, \_S531, \_S532, \_S533, \_S534, \_S530);





&#x20;   float2 \_S535 = \_S528 + \_S531;



\#line 56

&#x20;   float2 \_S536 = p\_45 \* (\_S285 \* ((float2)0.37999999523162842f \* \_S535));



\#line 53

&#x20;   float2 \_S537 = float2(\_S284.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S536\[int(0)] + \_S536\[int(1)]);



\#line 53

&#x20;   float2 \_S538 = \_S342;



\#line 53

&#x20;   float2 \_S539 = \_S342;



\#line 53

&#x20;   float \_S540 = 0.0f;



\#line 53

&#x20;   float \_S541 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value17\_0, \_S538, \_S539, \_S540, \_S541, \_S537);





&#x20;   float2 \_S542 = \_S535 + \_S538;



\#line 56

&#x20;   float2 \_S543 = p\_44 \* (\_S283 \* ((float2)0.37999999523162842f \* \_S542));



\#line 53

&#x20;   float2 \_S544 = float2(\_S282.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S543\[int(0)] + \_S543\[int(1)]);



\#line 53

&#x20;   float2 \_S545 = \_S342;



\#line 53

&#x20;   float2 \_S546 = \_S342;



\#line 53

&#x20;   float \_S547 = 0.0f;



\#line 53

&#x20;   float \_S548 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value15\_0, \_S545, \_S546, \_S547, \_S548, \_S544);





&#x20;   float2 \_S549 = \_S542 + \_S545;



\#line 56

&#x20;   float2 \_S550 = p\_43 \* (\_S281 \* ((float2)0.37999999523162842f \* \_S549));



\#line 53

&#x20;   float2 \_S551 = float2(\_S280.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S550\[int(0)] + \_S550\[int(1)]);



\#line 53

&#x20;   float2 \_S552 = \_S342;



\#line 53

&#x20;   float2 \_S553 = \_S342;



\#line 53

&#x20;   float \_S554 = 0.0f;



\#line 53

&#x20;   float \_S555 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value13\_0, \_S552, \_S553, \_S554, \_S555, \_S551);





&#x20;   float2 \_S556 = \_S549 + \_S552;



\#line 56

&#x20;   float2 \_S557 = p\_42 \* (\_S279 \* ((float2)0.37999999523162842f \* \_S556));



\#line 53

&#x20;   float2 \_S558 = float2(\_S278.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S557\[int(0)] + \_S557\[int(1)]);



\#line 53

&#x20;   float2 \_S559 = \_S342;



\#line 53

&#x20;   float2 \_S560 = \_S342;



\#line 53

&#x20;   float \_S561 = 0.0f;



\#line 53

&#x20;   float \_S562 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value11\_0, \_S559, \_S560, \_S561, \_S562, \_S558);





&#x20;   float2 \_S563 = \_S556 + \_S559;



\#line 56

&#x20;   float2 \_S564 = p\_41 \* (\_S277 \* ((float2)0.37999999523162842f \* \_S563));



\#line 53

&#x20;   float2 \_S565 = float2(\_S276.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S564\[int(0)] + \_S564\[int(1)]);



\#line 53

&#x20;   float2 \_S566 = \_S342;



\#line 53

&#x20;   float2 \_S567 = \_S342;



\#line 53

&#x20;   float \_S568 = 0.0f;



\#line 53

&#x20;   float \_S569 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value9\_0, \_S566, \_S567, \_S568, \_S569, \_S565);





&#x20;   float2 \_S570 = \_S563 + \_S566;



\#line 56

&#x20;   float2 \_S571 = p\_40 \* (\_S275 \* ((float2)0.37999999523162842f \* \_S570));



\#line 53

&#x20;   float2 \_S572 = float2(\_S274.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S571\[int(0)] + \_S571\[int(1)]);



\#line 53

&#x20;   float2 \_S573 = \_S342;



\#line 53

&#x20;   float2 \_S574 = \_S342;



\#line 53

&#x20;   float \_S575 = 0.0f;



\#line 53

&#x20;   float \_S576 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value7\_0, \_S573, \_S574, \_S575, \_S576, \_S572);





&#x20;   float2 \_S577 = \_S570 + \_S573;



\#line 56

&#x20;   float2 \_S578 = p\_39 \* (\_S273 \* ((float2)0.37999999523162842f \* \_S577));



\#line 53

&#x20;   float2 \_S579 = float2(\_S272.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S578\[int(0)] + \_S578\[int(1)]);



\#line 53

&#x20;   float2 \_S580 = \_S342;



\#line 53

&#x20;   float2 \_S581 = \_S342;



\#line 53

&#x20;   float \_S582 = 0.0f;



\#line 53

&#x20;   float \_S583 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value5\_0, \_S580, \_S581, \_S582, \_S583, \_S579);





&#x20;   float2 \_S584 = \_S577 + \_S580;



\#line 56

&#x20;   float2 \_S585 = p\_38 \* (\_S271 \* ((float2)0.37999999523162842f \* \_S584));



\#line 53

&#x20;   float2 \_S586 = float2(\_S270.value0\_2 \* s\_diff\_sumOfValues\_T\_0, \_S585\[int(0)] + \_S585\[int(1)]);



\#line 53

&#x20;   float2 \_S587 = \_S342;



\#line 53

&#x20;   float2 \_S588 = \_S342;



\#line 53

&#x20;   float \_S589 = 0.0f;



\#line 53

&#x20;   float \_S590 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value3\_1, \_S587, \_S588, \_S589, \_S590, \_S586);





&#x20;   float2 \_S591 = \_S584 + \_S587;



\#line 56

&#x20;   float2 \_S592 = p\_37 \* ((float2)0.37999999523162842f \* \_S591);



\#line 53

&#x20;   float2 \_S593 = float2(s\_diff\_sumOfValues\_T\_0, \_S592\[int(0)] + \_S592\[int(1)]);



\#line 53

&#x20;   float2 \_S594 = \_S342;



\#line 53

&#x20;   float2 \_S595 = \_S342;



\#line 53

&#x20;   float \_S596 = 0.0f;



\#line 53

&#x20;   float \_S597 = 0.0f;



\#line 53

&#x20;   s\_bwdProp\_wavedx\_0(\_S266.value1\_3.value1\_1, \_S594, \_S595, \_S596, \_S597, \_S593);



\#line 40

&#x20;   float \_S598 = 0.10000000149011612f \* (\_S346 + \_S352 + \_S359 + \_S366 + \_S373 + \_S380 + \_S387 + \_S394 + \_S401 + \_S408 + \_S415 + \_S422 + \_S429 + \_S436 + \_S443 + \_S450 + \_S457 + \_S464 + \_S471 + \_S478 + \_S485 + \_S492 + \_S499 + \_S506 + \_S513 + \_S520 + \_S527 + \_S534 + \_S541 + \_S548 + \_S555 + \_S562 + \_S569 + \_S576 + \_S583 + \_S590 + \_S597);



\#line 40

&#x20;   float2 \_S599 = \_S342;



\#line 40

&#x20;   s\_bwdProp\_length\_0(\_S269, \_S599, \_S598);



\#line 40

&#x20;   \_S267 = \_S591 + \_S594 + \_S599;



\#line 40

&#x20;   return;

}





\#line 40

void \_S600(inout DiffPair\_vectorx3Cfloatx2C2x3E\_0 \_S601, float \_S602)

{



\#line 40

&#x20;   Tuple\_6 \_S603 = s\_apply\_getwaves\_0(\_S601.primal\_0);



\#line 40

&#x20;   s\_paramCtx\_s\_bwdCallableCtx\_getwaves\_0 \_S604;



\#line 40

&#x20;   \_S604.value0\_12 = \_S601.primal\_0;



\#line 40

&#x20;   s\_bwdCallableCtx\_getwaves\_0 \_S605 = { \_S604, \_S603.value1\_2 };



\#line 40

&#x20;   s\_bwdProp\_getwaves\_0(\_S605, \_S601.differential\_0, \_S602);



\#line 40

&#x20;   return;

}





\#line 29

float2 wavedx\_0(float2 position\_0, float2 direction\_0, float frequency\_0, float timeshift\_0)

{



\#line 30

&#x20;   float x\_8 = dot(direction\_0, position\_0) \* frequency\_0 + timeshift\_0;

&#x20;   float wave\_0 = exp(sin(x\_8) - 1.0f);



&#x20;   return float2(wave\_0, - (wave\_0 \* cos(x\_8)));

}









float getwaves\_0(float2 position\_1)

{



\#line 40

&#x20;   float \_S606 = length(position\_1) \* 0.10000000149011612f;



\#line 50

&#x20;   float2 p\_73 = float2(sin(0.0f), cos(0.0f));





&#x20;   float2 res\_0 = wavedx\_0(position\_1, p\_73, 1.0f, globalParams\_0.time\_0 \* 5.0f + \_S606);





&#x20;   float2 \_S607 = position\_1 + p\_73 \* res\_0.y \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S608 = lerp(1.0f, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_74 = float2(sin(1232.39990234375f), cos(1232.39990234375f));





&#x20;   float2 res\_1 = wavedx\_0(\_S607, p\_74, 1.1799999475479126f, globalParams\_0.time\_0 \* 5.35000038146972656f + \_S606);





&#x20;   float2 \_S609 = \_S607 + p\_74 \* res\_1.y \* \_S608 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S610 = lerp(\_S608, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_75 = float2(sin(2464.7998046875f), cos(2464.7998046875f));





&#x20;   float2 res\_2 = wavedx\_0(\_S609, p\_75, 1.39239990711212158f, globalParams\_0.time\_0 \* 5.72450065612792969f + \_S606);





&#x20;   float2 \_S611 = \_S609 + p\_75 \* res\_2.y \* \_S610 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S612 = lerp(\_S610, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_76 = float2(sin(3697.19970703125f), cos(3697.19970703125f));





&#x20;   float2 res\_3 = wavedx\_0(\_S611, p\_76, 1.64303183555603027f, globalParams\_0.time\_0 \* 6.12521600723266602f + \_S606);





&#x20;   float2 \_S613 = \_S611 + p\_76 \* res\_3.y \* \_S612 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S614 = lerp(\_S612, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_77 = float2(sin(4929.599609375f), cos(4929.599609375f));





&#x20;   float2 res\_4 = wavedx\_0(\_S613, p\_77, 1.93877744674682617f, globalParams\_0.time\_0 \* 6.55398130416870117f + \_S606);





&#x20;   float2 \_S615 = \_S613 + p\_77 \* res\_4.y \* \_S614 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S616 = lerp(\_S614, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_78 = float2(sin(6161.99951171875f), cos(6161.99951171875f));





&#x20;   float2 res\_5 = wavedx\_0(\_S615, p\_78, 2.28775739669799805f, globalParams\_0.time\_0 \* 7.01276016235351562f + \_S606);





&#x20;   float2 \_S617 = \_S615 + p\_78 \* res\_5.y \* \_S616 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S618 = lerp(\_S616, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_79 = float2(sin(7394.3994140625f), cos(7394.3994140625f));





&#x20;   float2 res\_6 = wavedx\_0(\_S617, p\_79, 2.69955348968505859f, globalParams\_0.time\_0 \* 7.50365352630615234f + \_S606);





&#x20;   float2 \_S619 = \_S617 + p\_79 \* res\_6.y \* \_S618 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S620 = lerp(\_S618, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_80 = float2(sin(8626.798828125f), cos(8626.798828125f));





&#x20;   float2 res\_7 = wavedx\_0(\_S619, p\_80, 3.18547296524047852f, globalParams\_0.time\_0 \* 8.02890968322753906f + \_S606);





&#x20;   float2 \_S621 = \_S619 + p\_80 \* res\_7.y \* \_S620 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S622 = lerp(\_S620, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_81 = float2(sin(9859.19921875f), cos(9859.19921875f));





&#x20;   float2 res\_8 = wavedx\_0(\_S621, p\_81, 3.75885796546936035f, globalParams\_0.time\_0 \* 8.59093379974365234f + \_S606);





&#x20;   float2 \_S623 = \_S621 + p\_81 \* res\_8.y \* \_S622 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S624 = lerp(\_S622, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_82 = float2(sin(11091.599609375f), cos(11091.599609375f));





&#x20;   float2 res\_9 = wavedx\_0(\_S623, p\_82, 4.43545198440551758f, globalParams\_0.time\_0 \* 9.19229984283447266f + \_S606);





&#x20;   float2 \_S625 = \_S623 + p\_82 \* res\_9.y \* \_S624 \* 0.37999999523162842f;



\#line 63

&#x20;   float \_S626 = lerp(\_S624, 0.0f, 0.20000000298023224f);



\#line 50

&#x20;   float2 p\_83 = float2(sin(12324.0f), cos(12324.0f));





&#x20;   float2 res\_10 = wavedx\_0(\_S625, p\_83, 5.23383331298828125f, globalParams\_0.time\_0 \* 9.83576107025146484f + \_S606);



\#line 63

&#x20;   float \_S627 = lerp(\_S626, 0.0f, 0.20000000298023224f);



\#line 71

&#x20;   return (res\_0.x + res\_1.x \* \_S608 + res\_2.x \* \_S610 + res\_3.x \* \_S612 + res\_4.x \* \_S614 + res\_5.x \* \_S616 + res\_6.x \* \_S618 + res\_7.x \* \_S620 + res\_8.x \* \_S622 + res\_9.x \* \_S624 + res\_10.x \* \_S626 + wavedx\_0(\_S625 + p\_83 \* res\_10.y \* \_S626 \* 0.37999999523162842f, float2(sin(13556.400390625f), cos(13556.400390625f)), 6.17592287063598633f, globalParams\_0.time\_0 \* 10.52426528930664062f + \_S606).x \* \_S627) / (1.0f + \_S608 + \_S610 + \_S612 + \_S614 + \_S616 + \_S618 + \_S620 + \_S622 + \_S624 + \_S626 + \_S627);

}





\#line 188

struct imageMain\_slang\_Lambda\_imageMain\_1\_0

{

&#x20;   uint2 dispatchThreadID\_0;

};





\#line 188

imageMain\_slang\_Lambda\_imageMain\_1\_0 imageMain\_slang\_Lambda\_imageMain\_1\_x24init\_0(uint2 dispatchThreadID\_1)

{



\#line 188

&#x20;   imageMain\_slang\_Lambda\_imageMain\_1\_0 \_S628;



\#line 188

&#x20;   \_S628.dispatchThreadID\_0 = dispatchThreadID\_1;



\#line 188

&#x20;   return \_S628;

}





\#line 102

float3x3 createRotationMatrixAxisAngle\_0(float3 axis\_0, float angle\_0)

{



\#line 103

&#x20;   float s\_1 = sin(angle\_0);

&#x20;   float c\_0 = cos(angle\_0);

&#x20;   float oc\_0 = 1.0f - c\_0;



&#x20;   float \_S629 = axis\_0.x;



\#line 107

&#x20;   float \_S630 = oc\_0 \* \_S629;



\#line 107

&#x20;   float \_S631 = axis\_0.y;



\#line 107

&#x20;   float \_S632 = \_S630 \* \_S631;



\#line 107

&#x20;   float \_S633 = axis\_0.z;



\#line 107

&#x20;   float \_S634 = \_S633 \* s\_1;



\#line 107

&#x20;   float \_S635 = oc\_0 \* \_S633;



\#line 107

&#x20;   float \_S636 = \_S635 \* \_S629;



\#line 107

&#x20;   float \_S637 = \_S631 \* s\_1;

&#x20;   float \_S638 = oc\_0 \* \_S631;



\#line 108

&#x20;   float \_S639 = \_S638 \* \_S633;



\#line 108

&#x20;   float \_S640 = \_S629 \* s\_1;



\#line 106

&#x20;   return float3x3(\_S630 \* \_S629 + c\_0, \_S632 - \_S634, \_S636 + \_S637, \_S632 + \_S634, \_S638 \* \_S631 + c\_0, \_S639 - \_S640, \_S636 - \_S637, \_S639 + \_S640, \_S635 \* \_S633 + c\_0);

}





\#line 114

float3 getRay\_0(float2 fragCoord\_0, float2 resolution\_0)

{



\#line 115

&#x20;   float \_S641 = resolution\_0.x;



\#line 115

&#x20;   float \_S642 = resolution\_0.y;



\#line 115

&#x20;   float2 uv\_0 = (fragCoord\_0.xy / resolution\_0.xy \* 2.0f - 1.0f) \* float2(\_S641 / \_S642, 1.0f);





&#x20;   float3 proj\_0 = normalize(float3(uv\_0.x, uv\_0.y, 1.5f));



\#line 118

&#x20;   bool \_S643;

&#x20;   if(\_S641 < 40.0f)

&#x20;   {



\#line 119

&#x20;       \_S643 = true;



\#line 119

&#x20;   }

&#x20;   else

&#x20;   {



\#line 119

&#x20;       \_S643 = \_S642 < 40.0f;



\#line 119

&#x20;   }



\#line 119

&#x20;   if(\_S643)

&#x20;   {



\#line 120

&#x20;       return proj\_0;

&#x20;   }

&#x20;   float2 normalizedMouse\_0 = globalParams\_0.mousePosition\_0.xy / resolution\_0;

&#x20;   float3x3 \_S644 = createRotationMatrixAxisAngle\_0(float3(0.0f, -1.0f, 0.0f), 3.0f \* ((1.0f - normalizedMouse\_0.x + 0.5f) \* 2.0f - 1.0f));

&#x20;   float3 \_S645 = float3(1.0f, 0.0f, 0.0f);



\#line 124

&#x20;   float \_S646 = normalizedMouse\_0.y;



\#line 124

&#x20;   float \_S647;



\#line 124

&#x20;   if(\_S646 == 0.0f)

&#x20;   {



\#line 124

&#x20;       \_S647 = 0.34999999403953552f;



\#line 124

&#x20;   }

&#x20;   else

&#x20;   {



\#line 124

&#x20;       \_S647 = \_S646;



\#line 124

&#x20;   }

&#x20;   return mul(mul(\_S644, createRotationMatrixAxisAngle\_0(\_S645, 0.5f + 1.5f \* (\_S647 \* 2.0f - 1.0f))), proj\_0);

}





\#line 149

float3 getSunDirection\_0()

{



\#line 150

&#x20;   return normalize(float3(sin(globalParams\_0.time\_0), 1.0f, cos(globalParams\_0.time\_0)));

}





\#line 134

float3 extra\_cheap\_atmosphere\_0(float3 raydir\_0, float3 sundir\_0)

{



\#line 134

&#x20;   float3 \_S648 = sundir\_0;

&#x20;   \_S648\[int(1)] = max(sundir\_0.y, -0.07000000029802322f);

&#x20;   float \_S649 = raydir\_0.y;



\#line 136

&#x20;   float special\_trick\_0 = 1.0f / (\_S649 + 0.10000000149011612f);



\#line 141

&#x20;   float3 \_S650 = (float3)1.0f;



\#line 141

&#x20;   float3 \_S651 = (float3)0.0f;



\#line 141

&#x20;   float3 \_S652 = float3(5.5f, 13.0f, 22.39999961853027344f);







&#x20;   return max(\_S651, \_S652 / 22.39999961853027344f \* lerp(\_S650, max(\_S651, \_S650 - \_S652 / 22.39999961853027344f), (float3)(1.0f / (\_S648.y \* 11.0f + 1.0f))) - \_S652 \* 0.0020000000949949f \* (special\_trick\_0 + -6.0f \* \_S648.y \* \_S648.y)) \* (special\_trick\_0 \* (0.23999999463558197f + pow(abs(dot(\_S648, raydir\_0)), 2.0f) \* 0.23999999463558197f)) \* (1.0f + pow(1.0f - \_S649, 3.0f));

}





\#line 154

float3 getAtmosphere\_0(float3 dir\_0)

{



\#line 155

&#x20;   return extra\_cheap\_atmosphere\_0(dir\_0, getSunDirection\_0()) \* 0.5f;

}





float getSun\_0(float3 dir\_1)

{



\#line 160

&#x20;   return pow(max(0.0f, dot(dir\_1, getSunDirection\_0())), 720.0f) \* 210.0f;

}





float3 aces\_tonemap\_0(float3 color\_0)

{



\#line 177

&#x20;   float3 v\_0 = mul(color\_0, float3x3(0.59719002246856689f, 0.07599999755620956f, 0.0284000001847744f, 0.35457998514175415f, 0.9083399772644043f, 0.1338299959897995f, 0.04822999984025955f, 0.01565999910235405f, 0.83776998519897461f));





&#x20;   return pow(clamp(mul((v\_0 \* (v\_0 + 0.02457859925925732f) - 0.0000905370034161f) / (v\_0 \* (0.98372900485992432f \* v\_0 + 0.43295100331306458f) + 0.23808099329471588f), float3x3(1.60475003719329834f, -0.10208000242710114f, -0.00326999998651445f, -0.53108000755310059f, 1.10812997817993164f, -0.07276000082492828f, -0.07366999983787537f, -0.00604999996721745f, 1.0760200023651123f)), (float3)0.0f, (float3)1.0f), (float3)0.45454543828964233f);

}





\#line 129

float intersectPlane\_0(float3 origin\_0, float3 direction\_1, float3 point\_0, float3 normal\_0)

{



\#line 130

&#x20;   return clamp(dot(point\_0 - origin\_0, normal\_0) / dot(direction\_1, normal\_0), -1.0f, 9.991999e+06f);

}





\#line 75

float raymarchwater\_0(float3 camera\_0, float3 start\_0, float3 end\_0, float depth\_0)

{

&#x20;   float3 \_S653 = normalize(end\_0 - start\_0);



\#line 77

&#x20;   int i\_0 = int(0);



\#line 77

&#x20;   float3 pos\_0 = start\_0;

&#x20;   for(;;)

&#x20;   {



\#line 78

&#x20;       if(i\_0 < int(64))

&#x20;       {

&#x20;       }

&#x20;       else

&#x20;       {



\#line 78

&#x20;           break;

&#x20;       }

&#x20;       float height\_0 = getwaves\_0(pos\_0.xz) \* depth\_0 - depth\_0;



&#x20;       float \_S654 = pos\_0.y;



\#line 82

&#x20;       if((height\_0 + 0.00999999977648258f) > \_S654)

&#x20;       {



\#line 83

&#x20;           return distance(pos\_0, camera\_0);

&#x20;       }



&#x20;       float3 pos\_1 = pos\_0 + \_S653 \* (\_S654 - height\_0);



\#line 78

&#x20;       i\_0 = i\_0 + int(1);



\#line 78

&#x20;       pos\_0 = pos\_1;



\#line 78

&#x20;   }



\#line 90

&#x20;   return distance(start\_0, camera\_0);

}







float3 normal\_1(float2 pos\_2, float e\_0, float depth\_1)

{



\#line 96

&#x20;   float2 \_S655 = (float2)0.0f;



\#line 96

&#x20;   DiffPair\_vectorx3Cfloatx2C2x3E\_0 diffPos\_0;



\#line 96

&#x20;   diffPos\_0.primal\_0 = pos\_2;



\#line 96

&#x20;   diffPos\_0.differential\_0 = \_S655;

&#x20;   \_S600(diffPos\_0, 1.0f);

&#x20;   return normalize(float3(- diffPos\_0.differential\_0.x, 1.0f, - diffPos\_0.differential\_0.y));

}





\#line 188

float4 imageMain\_slang\_Lambda\_imageMain\_1\_x28x29\_0(imageMain\_slang\_Lambda\_imageMain\_1\_0 this\_0, int2 screenSize\_0)

{





&#x20;   float3 ray\_0 = getRay\_0(float2(this\_0.dispatchThreadID\_0.xy), float2(float(screenSize\_0.x), float(screenSize\_0.y)));

&#x20;   if((ray\_0.y) >= 0.0f)

&#x20;   {





&#x20;       return float4(aces\_tonemap\_0((getAtmosphere\_0(ray\_0) + getSun\_0(ray\_0)) \* 2.0f), 1.0f);

&#x20;   }



\#line 206

&#x20;   float3 origin\_1 = float3(globalParams\_0.time\_0 \* 2.0f, 1.5f, 1.0f);





&#x20;   float3 \_S656 = float3(0.0f, 1.0f, 0.0f);



\#line 215

&#x20;   float dist\_0 = raymarchwater\_0(origin\_1, origin\_1 + ray\_0 \* intersectPlane\_0(origin\_1, ray\_0, float3(0.0f, 0.0f, 0.0f), \_S656), origin\_1 + ray\_0 \* intersectPlane\_0(origin\_1, ray\_0, float3(0.0f, -1.0f, 0.0f), \_S656), 1.0f);

&#x20;   float3 waterHitPos\_0 = origin\_1 + ray\_0 \* dist\_0;



\#line 223

&#x20;   float3 N\_0 = lerp(normal\_1(waterHitPos\_0.xz, 0.00999999977648258f, 1.0f), \_S656, (float3)(0.80000001192092896f \* min(1.0f, sqrt(dist\_0 \* 0.00999999977648258f) \* 1.10000002384185791f)));





&#x20;   float fresnel\_0 = 0.03999999910593033f + 0.95999997854232788f \* pow(1.0f - max(0.0f, dot(- N\_0, ray\_0)), 5.0f);





&#x20;   float3 \_S657 = normalize(reflect(ray\_0, N\_0));



\#line 229

&#x20;   float3 R\_0 = \_S657;

&#x20;   R\_0\[int(1)] = abs(\_S657.y);



\#line 239

&#x20;   return float4(aces\_tonemap\_0((fresnel\_0 \* (getAtmosphere\_0(R\_0) + getSun\_0(R\_0)) + float3(0.02930000051856041f, 0.0697999969124794f, 0.17170000076293945f) \* 0.10000000149011612f \* (0.20000000298023224f + (waterHitPos\_0.y + 1.0f))) \* 2.0f), 1.0f);

}





\#line 188

float4 imageMain\_slang\_Lambda\_imageMain\_1\_x24\_syn\_x28x29\_0(imageMain\_slang\_Lambda\_imageMain\_1\_0 this\_1, int2 \_S658)

{



\#line 188

&#x20;   return imageMain\_slang\_Lambda\_imageMain\_1\_x28x29\_0(this\_1, \_S658);

}





\#line 7 "rendering.slang"

void drawPixel\_0(uint2 location\_0, imageMain\_slang\_Lambda\_imageMain\_1\_0 renderFunction\_0)

{

&#x20;   uint width\_0 = 0U;

&#x20;   uint height\_1 = 0U;

&#x20;   outputTexture\_0.GetDimensions(width\_0, height\_1);



\#line 11

&#x20;   float4 color\_1 = imageMain\_slang\_Lambda\_imageMain\_1\_x24\_syn\_x28x29\_0(renderFunction\_0, int2(int(width\_0), int(height\_1)));



\#line 11

&#x20;   bool \_S659;







&#x20;   if((location\_0.x) >= width\_0)

&#x20;   {



\#line 15

&#x20;       \_S659 = true;



\#line 15

&#x20;   }

&#x20;   else

&#x20;   {



\#line 15

&#x20;       \_S659 = (location\_0.y) >= height\_1;



\#line 15

&#x20;   }



\#line 15

&#x20;   if(\_S659)

&#x20;   {



\#line 16

&#x20;       return;

&#x20;   }

&#x20;   outputTexture\_0\[location\_0] = color\_1;

&#x20;   return;

}





\#line 186 "/user.slang"

\[shader("compute")]\[numthreads(16, 16, 1)]

void imageMain(uint2 dispatchThreadID\_2 : SV\_DispatchThreadID)

{



\#line 188

&#x20;   drawPixel\_0(dispatchThreadID\_2, imageMain\_slang\_Lambda\_imageMain\_1\_x24init\_0(dispatchThreadID\_2));



\#line 241

&#x20;   return;

}





