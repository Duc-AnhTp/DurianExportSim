// 界面可编辑属性
uniform sampler2D	_FaceTex;					// 透明度通道存储有符号距离
uniform float		_FaceUVSpeedX;
uniform float		_FaceUVSpeedY;
uniform fixed4		_FaceColor;					// 颜色与不透明度
uniform float		_FaceDilate;				// 范围为零至一
uniform float		_OutlineSoftness;			// 范围为零至一

uniform sampler2D	_OutlineTex;				// 颜色与不透明度
uniform float		_OutlineUVSpeedX;
uniform float		_OutlineUVSpeedY;
uniform fixed4		_OutlineColor;				// 颜色与不透明度
uniform float		_OutlineWidth;				// 范围为零至一

uniform float		_Bevel;						// 范围为零至一
uniform float		_BevelOffset;				// 范围为负一至一
uniform float		_BevelWidth;				// 范围为负一至一
uniform float		_BevelClamp;				// 范围为零至一
uniform float		_BevelRoundness;			// 范围为零至一

uniform sampler2D	_BumpMap;					// 法线贴图
uniform float		_BumpOutline;				// 范围为零至一
uniform float		_BumpFace;					// 范围为零至一

uniform samplerCUBE	_Cube;						// 立方体或球面贴图
uniform fixed4 		_ReflectFaceColor;			// 颜色强度
uniform fixed4		_ReflectOutlineColor;
// 已停用的设置 uniform float		_EnvTiltX;
// 已停用的设置 uniform float		_EnvTiltY;
uniform float3      _EnvMatrixRotation;
uniform float4x4	_EnvMatrix;

uniform fixed4		_SpecularColor;				// 颜色强度
uniform float		_LightAngle;				// 范围为零至一周
uniform float		_SpecularPower;				// 范围为零至一
uniform float		_Reflectivity;				// 范围为五至十五
uniform float		_Diffuse;					// 范围为零至一
uniform float		_Ambient;					// 范围为零至一

uniform fixed4		_UnderlayColor;				// 颜色与不透明度
uniform float		_UnderlayOffsetX;			// 范围为负一至一
uniform float		_UnderlayOffsetY;			// 范围为负一至一
uniform float		_UnderlayDilate;			// 范围为负一至一
uniform float		_UnderlaySoftness;			// 范围为零至一

uniform fixed4 		_GlowColor;					// 颜色与强度
uniform float 		_GlowOffset;				// 范围为负一至一
uniform float 		_GlowOuter;					// 范围为零至一
uniform float 		_GlowInner;					// 范围为零至一
uniform float 		_GlowPower;					// 取值为一和十七分之一

// 接口可编辑属性
uniform float 		_ShaderFlags;
uniform float		_WeightNormal;
uniform float		_WeightBold;

uniform float		_ScaleRatioA;
uniform float		_ScaleRatioB;
uniform float		_ScaleRatioC;

uniform float		_VertexOffsetX;
uniform float		_VertexOffsetY;

// 已停用的设置 uniform float		_UseClipRect;
uniform float		_MaskID;
uniform sampler2D	_MaskTex;
uniform float4		_MaskCoord;
uniform float4		_ClipRect;	// 左下角和右上角坐标
// 已停用的设置 uniform float		_MaskWipeControl;
// 已停用的设置 uniform float		_MaskEdgeSoftness;
// 已停用的设置 uniform fixed4		_MaskEdgeColor;
// 已停用的设置 uniform bool		_MaskInverse;

uniform float		_MaskSoftnessX;
uniform float		_MaskSoftnessY;

// 字体图集属性
uniform sampler2D	_MainTex;
uniform float		_TextureWidth;
uniform float		_TextureHeight;
uniform float 		_GradientScale;
uniform float		_ScaleX;
uniform float		_ScaleY;
uniform float		_PerspectiveFilter;
uniform float		_Sharpness;
