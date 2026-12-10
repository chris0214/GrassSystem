using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MeadowGrass.Editor
{
    public sealed class MeadowGrassShaderGUI : ShaderGUI
    {
        private static readonly HashSet<int> CleanedInvalidKeywordMaterials = new HashSet<int>();
        private static Texture2D cachedCrownAtlas;

        private bool colorsOpen = true;
        private bool shapeOpen;
        private bool windOpen;
        private bool lightOpen = true;
        private bool advancedOpen;
        private MaterialEditor editor;
        private MaterialProperty[] properties;
        private Material lastValidatedTarget;

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] materialProperties)
        {
            if (materialEditor == null || materialEditor.target == null) return;
            editor = materialEditor;
            properties = materialProperties;
            Material mat = editor.target as Material;
            if (mat == null) return;
            bool isProcedural = mat.HasProperty("_GrassData");

            EditorGUI.BeginChangeCheck();
            using (new MeadowEditorUI.WideModeScope(EditorGUIUtility.currentViewWidth))
            {
                DrawPresetToolbar(mat);
                GUILayout.Space(4f);

                if (MeadowEditorUI.DrawSectionHeader(ref colorsOpen, "表面色彩与地表融色"))
                {
                    using (new MeadowEditorUI.SectionBodyScope(6, 8, 2))
                    {
                        Property("_RootColor", "草根颜色", "草叶下部的颜色。");
                        Property("_TipColor", "草尖颜色", "草叶上部的颜色。");
                        Property("_GradientPower", "草根与草尖过渡", "数值越大，草根颜色覆盖的范围越大。");
                        Property("_ColorVariation", "颜色变化", "让整片草地出现自然的深浅差异。");
                        Property("_PatchSize", "色块大小（米）", "控制颜色变化和干草斑块的范围。");
                        if (mat.HasProperty("_MacroColorMix"))
                            Property("_MacroColorMix", "大范围色带", "用大尺度噪波打散小块重复斑点。");
                        if (mat.HasProperty("_StylizedColorMix"))
                        {
                            Property("_StylizedColorMix", "冷暖斑块混合", "在底色上叠加世界空间冷暖两层色块。");
                            if (mat.GetFloat("_StylizedColorMix") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_StylizedWarmColor", "暖色斑块", "暖色调斑块颜色。");
                                Property("_StylizedCoolColor", "冷色斑块", "冷色调斑块颜色。");
                                EditorGUI.indentLevel--;
                            }
                        }
                        if (mat.HasProperty("_LawnStripeStrength"))
                        {
                            Property("_LawnStripeStrength", "草坪压纹条带", "交替明暗修剪条纹，0 为关闭。");
                            if (mat.GetFloat("_LawnStripeStrength") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_LawnStripeWidth", "条带宽度（米）", "每条修剪带的宽度。");
                                EditorGUI.indentLevel--;
                            }
                        }
                        if (mat.HasProperty("_GroundColorBlend"))
                        {
                            Property("_GroundColorBlend", "地表融色强度", "0 关闭；配合烘焙的地表色图让草根贴合地面。");
                            if (mat.GetFloat("_GroundColorBlend") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_GroundColorHeight", "融地过渡高度", "控制地形色从草根向上过渡的范围。");
                                Texture("_GroundColorMap", "烘焙地形色图", "通过 GrassTool 烘焙生成的世界坐标地表色图。");
                                EditorGUI.indentLevel--;
                            }
                        }
                        Property("_DryColor", "干草颜色", "干草斑块使用的颜色。");
                        Property("_DryAmount", "干草比例", "0 为全绿，1 为整片干草。");
                        Texture("_ColorMap", "地面色块贴图", "可选。用世界坐标投射颜色，白色贴图不改变草色。");
                        MaterialProperty colorMapProp = FindProperty("_ColorMap", properties, false);
                        if (colorMapProp != null && colorMapProp.textureValue != null)
                        {
                            EditorGUI.indentLevel++;
                            Property("_ColorMapSize", "贴图覆盖大小（米）", "贴图按世界 XZ 坐标平铺。");
                            EditorGUI.indentLevel--;
                        }
                    }
                }

                if (MeadowEditorUI.DrawSectionHeader(ref shapeOpen, "草叶形状与花穗"))
                {
                    using (new MeadowEditorUI.SectionBodyScope(6, 8, 2))
                    {
                        if (mat.HasProperty("_BladeStyle"))
                            Property("_BladeStyle", "草簇造型", "0 自然细叶 / 1 饱满手绘 / 2 放射草簇 / 3 圆尖草团 / 4 平剪草坪 / 5 垫状苔藓。");
                        Property("_HeightScale", "草高倍率", "在生成的高度基础上整体调整。");
                        if (mat.HasProperty("_CanopyVariation"))
                            Property("_CanopyVariation", "高低层次", "拉开底层短草与表层长草的高度差。");
                        Property("_WidthScale", "草宽倍率", "在生成的宽度基础上整体调整。");
                        Property("_Bend", "自然弯曲", "无风时草叶自身的弧度，草根保持不动。");
                        if (mat.HasProperty("_ClumpCoherence"))
                        {
                            Property("_TipDroop", "草尖下垂", "控制曲线端点的垂直高度。");
                            Property("_ClumpCoherence", "区域形态一致度", "附近草叶共享部分朝向和高度，保留单叶差异。");
                            Property("_BladeRoundness", "草叶圆润法线", "用法线表现草叶横截面的弧度。");
                            Property("_ViewFacing", "侧视覆盖补偿", "侧视时有限调整草叶宽度方向，减少薄片消失。");
                            Property("_SideCurve", "横向弧度", "每片叶有稳定的随机侧弯。");
                            Property("_BladeTwist", "草尖扭转", "沿叶片曲线扭转，草根保持固定。");
                            Property("_BladeTaper", "收尖程度", "数值越大，叶片越早变细。");
                            if (mat.HasProperty("_InterleavedDirections"))
                                Property("_InterleavedDirections", "叶片交错朝向", "稳定错开同簇叶面，保留草根和花穗朝向。");
                            Texture("_MainTex", "叶片表面贴图", "可选草叶表面纹理；未开启贴图裁切时不触发透明裁切。");

                            MeadowEditorUI.SubSection("花穗与顶冠（需在 GrassTool 启用）");
                            Property("_PlumeColor", "花穗颜色", "须在 GrassTool 启用花穗几何。");
                            Property("_PlumeDensity", "带穗比例", "按草簇种子选择；启用穗部压缩后修改需更新缓存。");
                            Property("_PlumeWidth", "顶冠宽度", "顶冠横截面宽度。");
                            Property("_PlumeLength", "顶冠长度比例", "顶冠在穗秆上占用的比例。");
                            Property("_PlumeHeight", "穗秆高度倍率", "相对该草簇高度。");
                            Property("_PlumeFeather", "羽化边缘", "远处自动柔化边缘，减少闪点。");
                            Property("_PlumeVariation", "形态随机度", "按草簇种子改变穗长、穗宽和高度。");
                            Property("_PlumeArch", "垂散弧度", "调整穗秆与顶冠弯曲程度。");
                            if (mat.HasProperty("_CrownCluster"))
                                Property("_CrownCluster", "聚落集中度", "0 均匀分布；调高后按片成簇分布。");
                            if (mat.HasProperty("_CrownColorVariation"))
                                Property("_CrownColorVariation", "多色野花混播", "按区域混播多种野花颜色。");
                            if (mat.HasProperty("_CrownTex"))
                                Texture("_CrownTex", "顶冠图集贴图", "2×2 四象限植物顶冠图集（对应形态 1~4）。");
                        }
                    }
                }

                if (MeadowEditorUI.DrawSectionHeader(ref windOpen, "风场与自动阵风"))
                {
                    using (new MeadowEditorUI.SectionBodyScope(6, 8, 2))
                    {
                        Property("_WindStrength", "持续风力", "整片草地向同一个方向弯曲的力度。");
                        Property("_WindDirection", "风向（度）", "0 度朝世界 +Z，90 度朝世界 +X。");
                        Property("_WindSpeed", "风的速度", "设为 0 会冻结风与草浪的时间。");
                        Property("_GustStrength", "草浪力度", "大范围、成片起伏的力度。");
                        Property("_GustSize", "草浪大小（米）", "数值越大，草浪越宽。");
                        Property("_FlutterStrength", "草尖细动", "每株草略微不同的细小摆动。");
                        Property("_BladeStiffness", "草叶刚度", "数值越大，草叶受风弯曲的幅度越小。");
                        Property("_GustSharpness", "阵风集中程度", "调整草浪峰值的宽窄。");
                        Property("_WindTurbulence", "横向风扰动", "在主风向外加入局部横向变化。");
                        if (!mat.HasProperty("_VectorWind"))
                            Texture("_WindMap", "风噪声贴图", "可选。不指定时也有基础风变化。");
                        Property("_WindMapSize", "风变化范围（米）", "程序化模式控制向量风场的世界平铺周期。");
                        if (mat.HasProperty("_AutoGustEnabled"))
                        {
                            MeadowEditorUI.SubSection("自动随机阵风");
                            Property("_AutoGustEnabled", "自动生成阵风", "在世界坐标中连续生成移动风团，叠加到持续风和手动风场。");
                            if (mat.GetFloat("_AutoGustEnabled") > 0.5f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_AutoGustStrength", "随机阵风力度", "不需要运行控制器。设为 0 时关闭这一层风。");
                                Property("_AutoGustScale", "风团范围（米）", "控制连续风团的空间尺度。");
                                Property("_AutoGustSpeed", "风团移动（米每秒）", "沿主风向移动，仍受整体风速倍率影响。");
                                Property("_AutoGustDensity", "出现频繁程度", "调节有风区域比例，不是每秒精确生成次数。");
                                Property("_AutoGustInterval", "强弱变化周期（秒）", "整体风速为 1 时的秒数；风速提高会缩短实际周期。");
                                Property("_AutoGustVariation", "阵风方向摆动", "在主风向附近加入平滑的横向变化。");
                                Property("_AutoGustSeed", "阵风随机种子", "同一位置、时间与种子得到同一风场，不由镜头触发。");
                                EditorGUI.indentLevel--;
                            }
                        }
                    }
                }

                bool isNpr = mat.HasProperty("_LightingStyle") && mat.GetFloat("_LightingStyle") > 0.5f;
                if (MeadowEditorUI.DrawSectionHeader(ref lightOpen, "光照、云影与抗闪烁", isNpr ? "NPR" : "PBR"))
                {
                    using (new MeadowEditorUI.SectionBodyScope(6, 8, 2))
                    {
                        if (mat.HasProperty("_LightingStyle"))
                        {
                            Property("_LightingStyle", "光照风格", "PBR 使用物理反射模型；NPR 使用可调的分段明暗。");
                            if (!isNpr)
                            {
                                Property("_Roughness", "粗糙度", "越低，反光越集中。");
                                if (mat.HasProperty("_RoughnessGradient"))
                                    Property("_RoughnessGradient", "根尖光泽渐变", "草根偏哑光，草尖偏亮。");
                                if (mat.HasProperty("_WindSheen"))
                                {
                                    Property("_WindSheen", "风浪扫光", "受风倒伏区域增加柔和反光。");
                                    if (mat.GetFloat("_WindSheen") > 0.001f)
                                    {
                                        EditorGUI.indentLevel++;
                                        Property("_WindSheenColor", "扫光颜色", "风浪扫光色调。");
                                        EditorGUI.indentLevel--;
                                    }
                                }
                                if (mat.HasProperty("_LeafVeinStrength"))
                                    Property("_LeafVeinStrength", "叶脉微细节", "程序化纵向叶脉细节，远处自动淡出。");
                                if (mat.HasProperty("_BladeSilkSheen"))
                                {
                                    Property("_BladeSilkSheen", "叶面掠射高光", "增强弯曲叶面的掠射反光。");
                                    if (mat.GetFloat("_BladeSilkSheen") > 0.001f)
                                    {
                                        EditorGUI.indentLevel++;
                                        Property("_BladeSilkColor", "掠射高光色", "叶面掠射高光色调。");
                                        EditorGUI.indentLevel--;
                                    }
                                }
                                if (mat.HasProperty("_ShadowTintStrength"))
                                {
                                    Property("_ShadowTintStrength", "暗部冷色", "压深草根与背光面的冷色调。");
                                    if (mat.GetFloat("_ShadowTintStrength") > 0.001f)
                                    {
                                        EditorGUI.indentLevel++;
                                        Property("_ShadowTintColor", "暗部色调", "叠加到草根和暗部的色调。");
                                        EditorGUI.indentLevel--;
                                    }
                                }
                                if (mat.HasProperty("_CrownEmission"))
                                    Property("_CrownEmission", "花冠自发光", "仅对花冠生效，0 为关闭。");
                                Property("_ReflectionStrength", "反射探针强度", "使用场景反射探针与天空反射。");
                            }
                            else
                            {
                                Property("_NPRShadowColor", "暗部染色", "调整风格化暗部的颜色。");
                                Property("_NPRBands", "明暗层数", "2 到 5 层，可柔化边界。");
                                Property("_NPRSoftness", "边缘柔度", "降低硬分界带来的闪动。");
                                Property("_NPRThreshold", "亮面阈值", "调整受光面积。");
                                if (mat.HasProperty("_StylizedRimStrength"))
                                {
                                    Property("_StylizedRimStrength", "风格化边缘光", "迎光与侧光边缘高光强度。");
                                    if (mat.GetFloat("_StylizedRimStrength") > 0.001f)
                                    {
                                        EditorGUI.indentLevel++;
                                        Property("_StylizedRimPower", "边缘光锐度", "数值越大，边缘光越集中。");
                                        Property("_StylizedRimColor", "边缘光颜色", "风格化边缘高光颜色。");
                                        EditorGUI.indentLevel--;
                                    }
                                }
                            }
                        }
                        if (mat.HasProperty("_StylizedWindHighlight"))
                        {
                            Property("_StylizedWindHighlight", "风浪高光带", "随风浪强度显现的风格化风波亮带，0 为关闭。");
                            if (mat.GetFloat("_StylizedWindHighlight") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_StylizedWindHighlightColor", "风浪高光颜色", "风浪亮带叠加颜色。");
                                EditorGUI.indentLevel--;
                            }
                        }
                        if (mat.HasProperty("_NormalWaveStrength"))
                            Property("_NormalWaveStrength", "草尖法线麦浪", "随风微偏草尖法线，表现翻滚草浪；草根保持稳定。");
                        if (mat.HasProperty("_WindSparkle"))
                            Property("_WindSparkle", "每簇亮度起伏", "按簇加轻微亮度差，避免风浪高光过平。");
                        Property("_Translucency", "背光透亮", "朝光源方向看时，草叶呈现透亮感。");
                        Property("_TranslucencyPower", "透亮集中程度", "数值越大，透亮只出现在更集中的观察角度。");

                        if (mat.HasProperty("_ThinLeafTransmission"))
                        {
                            MeadowEditorUI.SubSection("薄叶透光与远景抗闪");
                            Property("_ThinLeafTransmission", "薄叶透光", "按叶面入射角与光学厚度调整透光；0 保留原背光。");
                            Property("_LeafThickness", "叶片光学厚度", "越薄透光越多，不改变网格厚度。");
                            Property("_TransmissionTint", "透射颜色", "只改变薄叶透光的颜色。");
                            Property("_TransmissionDistortion", "透光方向展开", "柔化透光方向，仍保留叶面朝向差异。");
                            Property("_TransmissionShadow", "透光接收阴影", "1 完整接收方向光阴影；点光与聚光始终保留距离衰减。");
                            Property("_DistanceRoughness", "远处最低粗糙度", "PBR 远景逐渐提高粗糙度，0 不提高。");
                            Property("_DistanceSpecularFade", "远处高光减弱", "PBR/NPR 远景逐渐减弱高光，0 保留原强度。");
                            Property("_SpecularAntialiasing", "细碎高光过滤", "缓和屏幕上过细的法线高光，0 关闭。");
                            Property("_LightingDistanceStart", "高光过渡起点（米）", "与草叶密度距离独立。");
                            Property("_LightingDistanceEnd", "高光过渡终点（米）", "双眼共用同一距离。");
                        }
                        if (!mat.HasProperty("_LightingStyle") || isNpr)
                        {
                            Property("_Specular", "草尖高光", "控制草尖轻微的反光。");
                            Property("_SpecularPower", "高光集中程度", "数值越大，高光越细。");
                            Property("_LightWrap", "光照柔和度", "减弱草叶背光面过黑的问题。");
                        }

                        MeadowEditorUI.SubSection("环境、阴影与飘动云影");
                        Property("_NormalBlend", "草叶明暗细节", "低值更接近柔和草毯，高值更突出每片草叶的朝向。");
                        Property("_RootOcclusion", "草根亮度", "压暗草根环境光，保留根部层次。");
                        Property("_AmbientStrength", "环境光强度", "使用场景环境光和 Light Probe。");
                        Property("_ShadowStrength", "接收主光阴影", "只调节主方向光阴影，不影响点光源衰减。");
                        if (mat.HasProperty("_CloudShadowStrength"))
                        {
                            Property("_CloudShadowStrength", "飘动云影强度", "大范围缓慢移动的云影遮挡，0 为关闭。");
                            if (mat.GetFloat("_CloudShadowStrength") > 0.001f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_CloudShadowScale", "云影尺度（米）", "每块云影覆盖的地面尺度。");
                                Property("_CloudShadowSpeed", "云影漂移速度", "顺主风向移动的速度。");
                                EditorGUI.indentLevel--;
                            }
                        }
                        Property("_AdditionalLights", "额外逐像素灯光", "启用额外点光源与聚光灯。每盏灯可能增加绘制开销。");
                    }
                }

                if (MeadowEditorUI.DrawSectionHeader(ref advancedOpen, "远景补色、距离裁剪与渲染"))
                {
                    using (new MeadowEditorUI.SectionBodyScope(6, 8, 2))
                    {
                        if (mat.HasProperty("_GroundCover"))
                        {
                            MeadowEditorUI.SubSection("远景地表补色");
                            Property("_GroundCover", "远景地表补色", "生成网格随绘制区域铺设，不修改 Terrain 材质。");
                            if (mat.GetFloat("_GroundCover") > 0.5f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_CoverStart", "地表补色起点 / 米", "从此距离逐渐出现地表覆盖。");
                                Property("_CoverEnd", "地表补色完整距离 / 米", "建议早于几何草完全淡出。");
                                Property("_CoverStrength", "地表补色强度", "与原有地面颜色混合。");
                                EditorGUI.indentLevel--;
                            }
                        }
                        MeadowEditorUI.SubSection("距离稀疏与阴影淡出");
                        Property("_DensityStart", "密度开始简化（米）", "连续密度模式按每片草根到镜头的距离简化，避免整块切换密度。");
                        Property("_DensityEnd", "密度达到远景比例（米）", "到达此距离后使用草地数据中的远景保留比例。");
                        Property("_ShadowFadeStart", "草地投影开始淡出（米）", "连续密度模式中按草叶逐渐淡出投影。");
                        Property("_ShadowFadeEnd", "草地投影完全隐藏（米）", "避免投影随方形区块突然开关。");
                        Property("_DistanceFade", "远处逐渐稀疏", "远处按株缩小并隐藏。双眼共用同一距离，避免左右眼不一致。");
                        MaterialProperty distFadeProp = FindProperty("_DistanceFade", properties, false);
                        if (distFadeProp != null && distFadeProp.floatValue > 0.5f)
                        {
                            EditorGUI.indentLevel++;
                            Property("_FadeStart", "开始稀疏（米）", "从当前渲染相机到草根的距离。");
                            Property("_FadeEnd", "完全隐藏（米）", "需要大于开始距离。");
                            EditorGUI.indentLevel--;
                        }
                        if (mat.HasProperty("_CullInMirror"))
                            Property("_CullInMirror", "VRChat 镜中隐藏几何草", "镜中隐藏草叶几何，仅保留地表补色以降低开销。");

                        MeadowEditorUI.SubSection("贴图裁切与渲染队列");
                        Property("_AlphaClip", "使用贴图裁切", "只在使用带透明通道的草叶贴图时启用。生成的草叶无需启用。");
                        MaterialProperty alphaClipProp = FindProperty("_AlphaClip", properties, false);
                        if (alphaClipProp != null && alphaClipProp.floatValue > 0.5f)
                        {
                            EditorGUI.indentLevel++;
                            Texture("_MainTex", "草叶贴图", "RGB 乘到草色，Alpha 控制裁切。");
                            Property("_Cutoff", "裁切阈值", "低于该透明度的区域不显示，也不投影。");
                            EditorGUI.indentLevel--;
                        }
                        if (!isProcedural)
                        {
                            Property("_UseBakedData", "使用生成器草地数据", "生成器网格保持勾选。导入普通草叶网格时关闭，原点应位于草根。");
                            MaterialProperty bakedProp = FindProperty("_UseBakedData", properties, false);
                            if (bakedProp != null && bakedProp.floatValue < 0.5f)
                            {
                                EditorGUI.indentLevel++;
                                Property("_MeshHeight", "原网格高度", "普通草叶网格未缩放前的本地 Y 轴高度，用来固定草根。");
                                EditorGUI.indentLevel--;
                            }
                        }
                        editor.EnableInstancingField();
                        editor.RenderQueueField();
                    }
                }
            }

            bool changed = EditorGUI.EndChangeCheck();
            if (changed || mat != lastValidatedTarget)
            {
                foreach (Object target in editor.targets)
                    ValidateMaterialSettings(target as Material);
                lastValidatedTarget = mat;
            }
        }

        private void DrawPresetToolbar(Material mat)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isNpr = mat.HasProperty("_LightingStyle") && mat.GetFloat("_LightingStyle") > 0.5f;
                GUILayout.Label("快捷预设", EditorStyles.label, GUILayout.Width(60f));

                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = !isNpr ? MeadowEditorUI.ActiveButtonTint : prevBg;
                if (GUILayout.Button("写实 PBR", EditorStyles.miniButtonLeft))
                    ApplyStyleToTargets(MeadowStylePreset.RealisticTsushima);

                GUI.backgroundColor = isNpr ? MeadowEditorUI.ActiveButtonTint : prevBg;
                if (GUILayout.Button("手绘 NPR", EditorStyles.miniButtonRight))
                    ApplyStyleToTargets(MeadowStylePreset.StylizedGenshin);
                GUI.backgroundColor = prevBg;

                GUILayout.Space(4f);
                if (GUILayout.Button("配色 ▾", EditorStyles.miniButton, GUILayout.Width(58f)))
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("初夏"), false, () => ApplyToTargets(0));
                    menu.AddItem(new GUIContent("秋草"), false, () => ApplyToTargets(1));
                    menu.AddItem(new GUIContent("庭院"), false, () => ApplyToTargets(2));
                    menu.ShowAsContext();
                }
            }
        }

        public override void ValidateMaterial(Material material) => ValidateMaterialSettings(material);

        private static void SetKeywordIfChanged(Material material, string keyword, bool enabled)
        {
            if (material.IsKeywordEnabled(keyword) == enabled) return;
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        public static void ValidateMaterialSettings(Material material)
        {
            if (material == null || material.shader == null) return;
            string shaderName = material.shader.name;
            bool isProcedural = shaderName == MeadowProceduralBuilder.ShaderName;
            bool isBaked = shaderName == "Meadow/Grass (BIRP)";
            if (!isProcedural && !isBaked) return;

            bool clipping = material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0.5f;
            SetKeywordIfChanged(material, "_ALPHATEST_ON", clipping);

            bool hadUnexpectedKeyword = false;
            string[] activeKeywords = material.shaderKeywords;
            for (int i = 0; i < activeKeywords.Length; i++)
            {
                string kw = activeKeywords[i];
                if (kw == "_ALPHATEST_ON") continue;
                if (isProcedural && (kw == "_MEADOW_NPR" || kw == "_MEADOW_ALPHATOMASK")) continue;
                material.DisableKeyword(kw);
                hadUnexpectedKeyword = true;
            }
            int matId = material.GetInstanceID();
            if (hadUnexpectedKeyword || !CleanedInvalidKeywordMaterials.Contains(matId))
            {
                var so = new SerializedObject(material);
                var invalidProp = so.FindProperty("m_InvalidKeywords");
                if (invalidProp != null && invalidProp.isArray && invalidProp.arraySize > 0)
                {
                    invalidProp.ClearArray();
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                CleanedInvalidKeywordMaterials.Add(matId);
            }

            string targetRenderType = clipping ? "TransparentCutout" : "Opaque";
            if (material.GetTag("RenderType", false, "") != targetRenderType)
                material.SetOverrideTag("RenderType", targetRenderType);
            if (!material.GetShaderPassEnabled("FORWARDADD"))
                material.SetShaderPassEnabled("FORWARDADD", true);
            if (material.HasProperty("_AdditionalLights"))
            {
                bool addLights = material.GetFloat("_AdditionalLights") > 0.5f;
                if (material.GetShaderPassEnabled("FORWARD_ADD") != addLights)
                    material.SetShaderPassEnabled("FORWARD_ADD", addLights);
            }
            if (material.HasProperty("_CrownTex") && material.GetTexture("_CrownTex") == null)
            {
                if (cachedCrownAtlas == null)
                {
                    cachedCrownAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MeadowGrass/Textures/Botanical Crowns.png");
                    if (cachedCrownAtlas == null)
                    {
                        string guidPath = AssetDatabase.GUIDToAssetPath("d84f91a2c3e547b8960123456789abcd");
                        if (!string.IsNullOrEmpty(guidPath))
                            cachedCrownAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(guidPath);
                    }
                }
                if (cachedCrownAtlas != null) material.SetTexture("_CrownTex", cachedCrownAtlas);
            }
            if (material.HasProperty("_MeadowAlphaToMask"))
            {
                bool plumesActive = !material.HasProperty("_MeadowPlumesActive") || material.GetFloat("_MeadowPlumesActive") > 0.5f;
                float plumeDensity = material.HasProperty("_PlumeDensity") ? material.GetFloat("_PlumeDensity") : 0f;
                bool needsAlphaToMask = clipping || (plumesActive && plumeDensity > 0.0001f);
                float maskVal = needsAlphaToMask ? 1f : 0f;
                if (material.GetFloat("_MeadowAlphaToMask") != maskVal)
                    material.SetFloat("_MeadowAlphaToMask", maskVal);
                if (isProcedural)
                    SetKeywordIfChanged(material, "_MEADOW_ALPHATOMASK", needsAlphaToMask);
            }
            if (material.HasProperty("_FadeStart") && material.HasProperty("_FadeEnd"))
            {
                float fadeStart = Mathf.Max(0, material.GetFloat("_FadeStart"));
                float fadeEnd = Mathf.Max(fadeStart + 0.1f, material.GetFloat("_FadeEnd"));
                if (material.GetFloat("_FadeStart") != fadeStart) material.SetFloat("_FadeStart", fadeStart);
                if (material.GetFloat("_FadeEnd") != fadeEnd) material.SetFloat("_FadeEnd", fadeEnd);
            }
            if (material.HasProperty("_MeshHeight"))
            {
                float mh = Mathf.Max(0.001f, material.GetFloat("_MeshHeight"));
                if (material.GetFloat("_MeshHeight") != mh) material.SetFloat("_MeshHeight", mh);
            }
            if (material.HasProperty("_ColorMapSize"))
            {
                float cms = Mathf.Max(0.01f, material.GetFloat("_ColorMapSize"));
                if (material.GetFloat("_ColorMapSize") != cms) material.SetFloat("_ColorMapSize", cms);
            }
            if (material.HasProperty("_DensityStart") && material.HasProperty("_DensityEnd"))
            {
                float densityStart = Mathf.Max(0, material.GetFloat("_DensityStart"));
                float densityEnd = Mathf.Max(densityStart + 0.1f, material.GetFloat("_DensityEnd"));
                if (material.GetFloat("_DensityStart") != densityStart) material.SetFloat("_DensityStart", densityStart);
                if (material.GetFloat("_DensityEnd") != densityEnd) material.SetFloat("_DensityEnd", densityEnd);
            }
            if (material.HasProperty("_ShadowFadeStart") && material.HasProperty("_ShadowFadeEnd"))
            {
                float shadowStart = Mathf.Max(0, material.GetFloat("_ShadowFadeStart"));
                float shadowEnd = Mathf.Max(shadowStart + 0.1f, material.GetFloat("_ShadowFadeEnd"));
                if (material.GetFloat("_ShadowFadeStart") != shadowStart) material.SetFloat("_ShadowFadeStart", shadowStart);
                if (material.GetFloat("_ShadowFadeEnd") != shadowEnd) material.SetFloat("_ShadowFadeEnd", shadowEnd);
            }
            if (material.HasProperty("_LightingDistanceStart") && material.HasProperty("_LightingDistanceEnd"))
            {
                float lightStart = Mathf.Max(0, material.GetFloat("_LightingDistanceStart"));
                float lightEnd = Mathf.Max(lightStart + 0.1f, material.GetFloat("_LightingDistanceEnd"));
                if (material.GetFloat("_LightingDistanceStart") != lightStart) material.SetFloat("_LightingDistanceStart", lightStart);
                if (material.GetFloat("_LightingDistanceEnd") != lightEnd) material.SetFloat("_LightingDistanceEnd", lightEnd);
            }
            if (material.HasProperty("_VectorWind"))
            {
                if (material.HasProperty("_WindMapSize"))
                {
                    float wms = Mathf.Clamp(material.GetFloat("_WindMapSize"), 16, 256);
                    if (material.GetFloat("_WindMapSize") != wms) material.SetFloat("_WindMapSize", wms);
                }
                MeadowProceduralBuilder.SyncWind(material);
            }
            if (material.HasProperty("_LightingStyle"))
            {
                SetKeywordIfChanged(material, "_MEADOW_NPR", material.GetFloat("_LightingStyle") > 0.5f);
                if (material.HasProperty("_NPRBands"))
                {
                    float bands = Mathf.Clamp(Mathf.Round(material.GetFloat("_NPRBands")), 2, 5);
                    if (material.GetFloat("_NPRBands") != bands) material.SetFloat("_NPRBands", bands);
                }
                if (material.HasProperty("_CoverStart") && material.HasProperty("_CoverEnd"))
                {
                    float coverStart = Mathf.Max(0, material.GetFloat("_CoverStart"));
                    float coverEnd = Mathf.Max(coverStart + 0.1f, material.GetFloat("_CoverEnd"));
                    if (material.GetFloat("_CoverStart") != coverStart) material.SetFloat("_CoverStart", coverStart);
                    if (material.GetFloat("_CoverEnd") != coverEnd) material.SetFloat("_CoverEnd", coverEnd);
                }
                if (material.HasProperty("_GroundCover"))
                    MeadowGroundCover.Sync(material);
            }
        }

        public static void ApplyPreset(Material material, int preset)
        {
            if (material == null) return;
            if (preset == 1)
            {
                SetColor(material, "_RootColor", new Color(0.25f, 0.27f, 0.075f));
                SetColor(material, "_TipColor", new Color(0.68f, 0.68f, 0.30f));
                SetColor(material, "_DryColor", new Color(0.80f, 0.71f, 0.42f));
                SetFloat(material, "_DryAmount", 0.62f);
                SetFloat(material, "_Bend", 0.3f);
                SetFloat(material, "_WindStrength", 0.26f);
                SetFloat(material, "_GustStrength", 0.36f);
            }
            else if (preset == 2)
            {
                SetColor(material, "_RootColor", new Color(0.045f, 0.18f, 0.09f));
                SetColor(material, "_TipColor", new Color(0.26f, 0.59f, 0.31f));
                SetColor(material, "_DryColor", new Color(0.58f, 0.65f, 0.35f));
                SetFloat(material, "_DryAmount", 0.015f);
                SetFloat(material, "_Bend", 0.12f);
                SetFloat(material, "_WindStrength", 0.12f);
                SetFloat(material, "_GustStrength", 0.14f);
            }
            else
            {
                SetColor(material, "_RootColor", new Color(0.10f, 0.22f, 0.06f));
                SetColor(material, "_TipColor", new Color(0.48f, 0.66f, 0.18f));
                SetColor(material, "_DryColor", new Color(0.72f, 0.64f, 0.32f));
                SetFloat(material, "_DryAmount", 0.08f);
                SetFloat(material, "_Bend", 0.18f);
                SetFloat(material, "_WindStrength", 0.22f);
                SetFloat(material, "_GustStrength", 0.3f);
            }
            SetFloat(material, "_Preset", preset);
            material.enableInstancing = true;
            ValidateMaterialSettings(material);
        }

        public static void ApplyColors(Material material, int preset)
        {
            if (material == null) return;
            bool hasBend = material.HasProperty("_Bend");
            bool hasWind = material.HasProperty("_WindStrength");
            bool hasGust = material.HasProperty("_GustStrength");
            float bend = hasBend ? material.GetFloat("_Bend") : 0f;
            float wind = hasWind ? material.GetFloat("_WindStrength") : 0f;
            float gust = hasGust ? material.GetFloat("_GustStrength") : 0f;
            ApplyPreset(material, preset);
            if (hasBend) material.SetFloat("_Bend", bend);
            if (hasWind) material.SetFloat("_WindStrength", wind);
            if (hasGust) material.SetFloat("_GustStrength", gust);
            ValidateMaterialSettings(material);
        }

        private void ApplyToTargets(int preset)
        {
            editor.RegisterPropertyChangeUndo("草地配色");
            foreach (Object target in editor.targets)
            {
                var mat = target as Material;
                if (mat == null) continue;
                ApplyPreset(mat, preset);
                EditorUtility.SetDirty(mat);
            }
            lastValidatedTarget = null;
            GUI.FocusControl(null);
        }

        private void ApplyStyleToTargets(MeadowStylePreset preset)
        {
            editor.RegisterPropertyChangeUndo(preset == MeadowStylePreset.StylizedGenshin ? "应用手绘风格预设" : "应用写实物理预设");
            foreach (Object target in editor.targets)
            {
                var mat = target as Material;
                if (mat == null) continue;
                MeadowStylePresets.Apply(mat, preset);
                EditorUtility.SetDirty(mat);
            }
            lastValidatedTarget = null;
            GUI.FocusControl(null);
        }

        private static void SetFloat(Material material, string name, float value)
        {
            if (material.HasProperty(name)) material.SetFloat(name, value);
        }

        private static void SetColor(Material material, string name, Color value)
        {
            if (material.HasProperty(name)) material.SetColor(name, value);
        }

        private void Property(string name, string label, string tooltip)
        {
            MaterialProperty prop = FindProperty(name, properties, false);
            if (prop != null) editor.ShaderProperty(prop, new GUIContent(label, tooltip));
        }

        private void Texture(string name, string label, string tooltip)
        {
            MaterialProperty prop = FindProperty(name, properties, false);
            if (prop != null) editor.TexturePropertySingleLine(new GUIContent(label, tooltip), prop);
        }
    }
}
