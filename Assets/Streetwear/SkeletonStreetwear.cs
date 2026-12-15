using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Добавь на корень обычного скелета там, где уже стоит Animator.
// Модель одежды служит источником меша. В сцене используются кости самого игрока.
[DisallowMultipleComponent]
public sealed class SkeletonStreetwear : MonoBehaviour
{
    [Tooltip("Обычно определяется автоматически. При необходимости укажи тело SM_Skeleton_Base.")]
    [SerializeField] private SkinnedMeshRenderer skeletonBody = null;

    private GameObject outfit;
    private readonly List<Material> runtimeMaterials = new List<Material>();

    private static Color32 Tint(string name)
    {
        switch (name.Split('.')[0].Split(' ')[0])
        {
            case "Carbon": return new Color32(24, 25, 35, 255);
            case "Rib": return new Color32(39, 40, 48, 255);
            case "Onyx": return new Color32(16, 16, 25, 255);
            case "Royal": return new Color32(17, 65, 196, 255);
            case "Thread": return new Color32(35, 85, 215, 255);
            case "Navy": return new Color32(12, 32, 93, 255);
            case "Chalk": return new Color32(252, 251, 239, 255);
            case "Chili": return new Color32(204, 23, 20, 255);
            case "Blaze": return new Color32(255, 72, 17, 255);
            case "Amber": return new Color32(255, 138, 10, 255);
            case "Sun": return new Color32(255, 206, 37, 255);
            case "Gold": return new Color32(236, 185, 69, 255);
            case "Underbill": return new Color32(23, 75, 58, 255);
            default: return new Color32(24, 25, 35, 255);
        }
    }

    private Material[] ClothesMaterials(Material[] imported)
    {
        var pipeline = GraphicsSettings.currentRenderPipeline;
        string shaderName = !pipeline ? "Standard" :
            pipeline.GetType().Name.Contains("HDRenderPipeline") ? "HDRP/Lit" : "Universal Render Pipeline/Lit";
        Shader shader = Shader.Find(shaderName);
        if (!shader || !shader.isSupported) return imported;

        var result = new Material[imported.Length];
        for (int i = 0; i < imported.Length; i++)
        {
            if (!imported[i]) continue;
            string label = imported[i].name;
            var material = new Material(shader) { name = label };
            Color tint = Tint(label);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            bool foil = label.StartsWith("Gold");
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", foil ? 0.62f : 0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", foil ? 0.52f : 0.16f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", foil ? 0.52f : 0.16f);
            result[i] = material;
            runtimeMaterials.Add(material);
        }
        return result;
    }

    private void Start()
    {
        if (!skeletonBody)
        {
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.sharedMesh) continue;
                if (renderer.name == "SM_Skeleton_Base") { skeletonBody = renderer; break; }
                if (!skeletonBody) skeletonBody = renderer;
            }
        }
        if (!skeletonBody || !skeletonBody.sharedMesh)
        {
            Debug.LogError("Skeleton Streetwear: укажи тело скелета в поле Skeleton Body.", this);
            return;
        }
        foreach (var slot in skeletonBody.sharedMaterials)
        {
            if (slot && slot.name.StartsWith("Royal") && skeletonBody.sharedMesh.subMeshCount >= 14)
            {
                Debug.LogWarning("Скелет уже в кепке и футболке. Второй комплект не нужен.", this);
                return;
            }
        }

        GameObject asset = Resources.Load<GameObject>("BonesOutfit/SkateSet");
        var source = asset ? asset.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
        if (!source || !source.sharedMesh)
        {
            Debug.LogError("Скопируй Streetwear целиком. Нужен файл Resources/BonesOutfit/SkateSet.fbx.", this);
            return;
        }
        var original = new Dictionary<string, Transform>();
        foreach (var joint in GetComponentsInChildren<Transform>(true))
            if (!original.ContainsKey(joint.name)) original.Add(joint.name, joint);
        foreach (var joint in skeletonBody.bones)
            if (joint) original[joint.name] = joint;

        var sourceBones = source.bones;
        if (sourceBones.Length == 0)
        {
            Debug.LogError("Для SkateSet выбери Rig → Generic и отключи Optimize Game Objects.", this);
            return;
        }
        var mapped = new Transform[sourceBones.Length];
        for (int i = 0; i < sourceBones.Length; ++i)
        {
            if (!sourceBones[i] || !original.TryGetValue(sourceBones[i].name, out mapped[i]))
            {
                string joint = sourceBones[i] ? sourceBones[i].name : i.ToString();
                Debug.LogError("Не нашёл кость " + joint + ". Проверь исходный скелет Bip01, Rig → Generic и отключи Optimize Game Objects.", this);
                return;
            }
        }

        outfit = new GameObject("LA + Thrasher");
        outfit.SetActive(false);
        outfit.layer = skeletonBody.gameObject.layer;
        outfit.transform.SetParent(skeletonBody.transform, false);
        var skin = outfit.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = source.sharedMesh;
        skin.bones = mapped;
        skin.rootBone = skeletonBody.rootBone;
        skin.quality = SkinQuality.Bone4;
        skin.updateWhenOffscreen = true;
        skin.localBounds = skeletonBody.localBounds;
        skin.sharedMaterials = ClothesMaterials(source.sharedMaterials);
        outfit.SetActive(isActiveAndEnabled);
    }

    private void OnEnable() { if (outfit) outfit.SetActive(true); }
    private void OnDisable() { if (outfit) outfit.SetActive(false); }

    private void OnDestroy()
    {
        if (outfit) Destroy(outfit);
        foreach (var material in runtimeMaterials) if (material) Destroy(material);
    }
}
