using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;
using UFMT.Core;
using UFMT.UI;

namespace UFMT.FnAssets
{
    internal sealed class VariantBaseMaterial
    {
        public string Name { get; set; } = string.Empty;
        public string Diffuse { get; set; } = string.Empty;
        public string Mask { get; set; } = string.Empty;
        public string Normal { get; set; } = string.Empty;
        public string Specular { get; set; } = string.Empty;
        public bool Swizzle { get; set; }
        public bool UseSkinBoostColor { get; set; }
        public float SbcRed { get; set; }
        public float SbcGreen { get; set; }
        public float SbcBlue { get; set; }
        public float SbcAlpha { get; set; }
    }

    internal sealed class ResolvedVariantMaterial
    {
        public string BaseMaterialName { get; set; } = string.Empty;
        public string VariantMaterialName { get; set; } = string.Empty;
        public string Diffuse { get; set; } = string.Empty;
        public string Mask { get; set; } = string.Empty;
        public string Normal { get; set; } = string.Empty;
        public string Specular { get; set; } = string.Empty;
        public bool Swizzle { get; set; }
        public bool UseSkinBoostColor { get; set; }
        public float SbcRed { get; set; }
        public float SbcGreen { get; set; }
        public float SbcBlue { get; set; }
        public float SbcAlpha { get; set; }
    }

    internal sealed class ResolvedVariantMesh
    {
        public string PartType { get; set; } = string.Empty;
        public string MeshName { get; set; } = string.Empty;
        public string CharacterPartName { get; set; } = string.Empty;
        public string FbxPath { get; set; } = string.Empty;
        public string PskPath { get; set; } = string.Empty;
    }

    internal sealed class ResolvedVariant
    {
        public string Name { get; set; } = string.Empty;
        public string SmallIcon { get; set; } = string.Empty;
        public string LargeIcon { get; set; } = string.Empty;
        public string StyleType { get; set; } = CosmeticVariant.StyleTypeMaterial;
        public List<ResolvedVariantMaterial> Materials { get; set; } = new();
        public ResolvedVariantMesh Mesh { get; set; }
    }

    internal static class VariantAssetCreator
    {
        internal const string VariantChannelTag = "Cosmetics.Variant.Channel.Material";
        internal const string VariantPartChannelTag = "Cosmetics.Variant.Channel.Parts";
        internal const string VariantMeshChannelTag = "Cosmetics.Variant.Channel.Mesh";
        internal const string VariantChannelName = "Style";
        internal const string VariantOptionTagPrefix = "Cosmetics.Variant.Property.Stage";

        private static readonly Regex ValidAssetNameRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);

        internal static string GetVariantMaterialName(string baseMaterialName, int variantIndex) => $"{baseMaterialName}_V{variantIndex + 1}";

        private static bool IsValidAssetName(string name) => !string.IsNullOrEmpty(name) && name.Length <= 200 && ValidAssetNameRegex.IsMatch(name);

        // styleType: Material-Style swaps textures, Mesh-Style swaps the mesh (new character part for skins, swapped skeletal mesh for pickaxes).
        // sourcePath is the cosmetic's Source folder; skinPartTypes is passed for skins (variant meshes live in Source\\VariantMeshes\\<PartType>\\) and is null for pickaxes (Source\\VariantMeshes\\*.psk).
        internal static bool TryResolveVariants(IReadOnlyList<CosmeticVariant> variants, IReadOnlyList<VariantBaseMaterial> baseMaterials,
            IReadOnlyList<string> availableTextures, out List<ResolvedVariant> resolvedVariants, out string error,
            string sourcePath = null, IReadOnlyList<string> skinPartTypes = null, string codename = null)
        {
            resolvedVariants = new List<ResolvedVariant>();
            error = null;
            if (variants == null || variants.Count == 0) return true;

            bool hasMaterialStyleVariant = variants.Any(v => v != null && CosmeticVariant.NormalizeStyleType(v.StyleType) != CosmeticVariant.StyleTypeMesh);
            if (hasMaterialStyleVariant && (baseMaterials == null || baseMaterials.Count == 0))
            {
                error = "Cannot export variants: the cosmetic has no materials.";
                return false;
            }

            HashSet<string> textureSet = new(availableTextures ?? Array.Empty<string>(), StringComparer.Ordinal);
            HashSet<string> usedAssetNames = new(StringComparer.OrdinalIgnoreCase);
            foreach (VariantBaseMaterial baseMaterial in baseMaterials ?? Array.Empty<VariantBaseMaterial>())
            {
                if (string.IsNullOrWhiteSpace(baseMaterial.Name))
                {
                    error = "Cannot export variants: a base material has no name.";
                    return false;
                }
                if (!IsValidAssetName(baseMaterial.Name))
                {
                    error = $"Cannot export variants: material name \"{baseMaterial.Name}\" is not a valid asset name.";
                    return false;
                }
                if (!usedAssetNames.Add(baseMaterial.Name))
                {
                    error = $"Cannot export variants: material name \"{baseMaterial.Name}\" exists more than once.";
                    return false;
                }
                if (string.IsNullOrEmpty(baseMaterial.Diffuse) || string.IsNullOrEmpty(baseMaterial.Mask) ||
                    string.IsNullOrEmpty(baseMaterial.Normal) || string.IsNullOrEmpty(baseMaterial.Specular))
                {
                    error = $"Cannot export variants: material \"{baseMaterial.Name}\" does not have all textures (Diffuse, Mask, Normal, Specular) assigned.";
                    return false;
                }
            }

            HashSet<string> variantNames = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < variants.Count; i++)
            {
                CosmeticVariant variant = variants[i];
                if (variant == null)
                {
                    error = $"Variant {i + 1} is empty.";
                    return false;
                }

                string name = (variant.Name ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    error = $"Variant {i + 1}: the style name cannot be empty.";
                    return false;
                }
                if (!variantNames.Add(name))
                {
                    error = $"Variant \"{name}\": the style name is used more than once. Every variant needs a unique name.";
                    return false;
                }

                string smallIcon = (variant.SmallIcon ?? string.Empty).Trim();
                if (smallIcon.Length > 0 && !textureSet.Contains(smallIcon))
                {
                    error = $"Variant \"{name}\": small icon texture \"{smallIcon}\" does not exist in the Textures folder.";
                    return false;
                }
                string largeIcon = (variant.LargeIcon ?? string.Empty).Trim();
                if (largeIcon.Length > 0 && !textureSet.Contains(largeIcon))
                {
                    error = $"Variant \"{name}\": large icon texture \"{largeIcon}\" does not exist in the Textures folder.";
                    return false;
                }

                string styleType = CosmeticVariant.NormalizeStyleType(variant.StyleType);
                ResolvedVariant resolved = new() { Name = name, SmallIcon = smallIcon, LargeIcon = largeIcon, StyleType = styleType };

                if (styleType == CosmeticVariant.StyleTypeMesh)
                {
                    string meshKey = (variant.Mesh ?? string.Empty).Trim().Replace('\\', '/');
                    if (meshKey.Length == 0)
                    {
                        error = skinPartTypes != null
                            ? $"Variant \"{name}\": Mesh-Style needs a variant mesh. Put a .psk file into Source\\VariantMeshes\\<PartType>\\ and select it for this variant."
                            : $"Variant \"{name}\": Mesh-Style needs a variant mesh. Put a .psk file into Source\\VariantMeshes\\ and select it for this variant.";
                        return false;
                    }
                    if (string.IsNullOrEmpty(sourcePath) || string.IsNullOrEmpty(codename))
                    {
                        error = $"Variant \"{name}\": cannot resolve the variant mesh without the cosmetic's Source folder.";
                        return false;
                    }

                    string partType = string.Empty;
                    string meshFile;
                    string meshName;
                    string characterPartName = string.Empty;
                    string pskPath;
                    string fbxPath;
                    int variantNumber = i + 1;

                    if (skinPartTypes != null)
                    {
                        string[] meshParts = meshKey.Split('/');
                        if (meshParts.Length != 2 || meshParts[0].Length == 0 || meshParts[1].Length == 0)
                        {
                            error = $"Variant \"{name}\": variant mesh \"{meshKey}\" must be stored as Source\\VariantMeshes\\<PartType>\\<name>.psk (PartType: {string.Join(", ", skinPartTypes)}).";
                            return false;
                        }
                        partType = skinPartTypes.FirstOrDefault(t => string.Equals(t, meshParts[0], StringComparison.OrdinalIgnoreCase));
                        if (partType == null)
                        {
                            error = $"Variant \"{name}\": \"{meshParts[0]}\" is not a supported character part type. Supported: {string.Join(", ", skinPartTypes)}.";
                            return false;
                        }
                        meshFile = meshParts[1];
                        if (!IsValidAssetName(meshFile))
                        {
                            error = $"Variant \"{name}\": variant mesh name \"{meshFile}\" is not valid. Use only letters, numbers and underscores.";
                            return false;
                        }
                        pskPath = Path.Combine(sourcePath, "VariantMeshes", partType, $"{meshFile}.psk");
                        if (!File.Exists(pskPath))
                        {
                            error = $"Variant \"{name}\": variant mesh file \"{pskPath}\" does not exist. Put the .psk file into Source\\VariantMeshes\\{partType} for this part type.";
                            return false;
                        }
                        meshName = $"{codename}_{partType}_V{variantNumber}";
                        characterPartName = $"CP_{partType}_{codename}_V{variantNumber}";
                        fbxPath = Path.Combine(sourcePath, "Fbx", partType, meshName);
                    }
                    else
                    {
                        if (meshKey.Contains('/'))
                        {
                            error = $"Variant \"{name}\": variant mesh \"{meshKey}\" must be a .psk file directly inside Source\\VariantMeshes.";
                            return false;
                        }
                        meshFile = meshKey;
                        if (!IsValidAssetName(meshFile))
                        {
                            error = $"Variant \"{name}\": variant mesh name \"{meshFile}\" is not valid. Use only letters, numbers and underscores.";
                            return false;
                        }
                        pskPath = Path.Combine(sourcePath, "VariantMeshes", $"{meshFile}.psk");
                        if (!File.Exists(pskPath))
                        {
                            error = $"Variant \"{name}\": variant mesh file \"{pskPath}\" does not exist. Put the .psk file directly into Source\\VariantMeshes.";
                            return false;
                        }
                        meshName = $"SK_{codename}_V{variantNumber}";
                        fbxPath = Path.Combine(sourcePath, "Fbx", "VariantMeshes", meshName);
                    }

                    if (!IsValidAssetName(meshName) || (characterPartName.Length > 0 && !IsValidAssetName(characterPartName)))
                    {
                        error = $"Variant \"{name}\": the generated variant mesh name \"{meshName}\" is not valid.";
                        return false;
                    }
                    if (!usedAssetNames.Add(meshName))
                    {
                        error = $"Variant \"{name}\": the generated variant mesh name \"{meshName}\" conflicts with another asset name.";
                        return false;
                    }
                    if (characterPartName.Length > 0 && !usedAssetNames.Add(characterPartName))
                    {
                        error = $"Variant \"{name}\": the generated character part name \"{characterPartName}\" conflicts with another asset name.";
                        return false;
                    }

                    resolved.Mesh = new ResolvedVariantMesh
                    {
                        PartType = partType,
                        MeshName = meshName,
                        CharacterPartName = characterPartName,
                        FbxPath = fbxPath,
                        PskPath = pskPath
                    };
                    resolvedVariants.Add(resolved);
                    continue;
                }

                if (variant.Materials != null)
                {
                    foreach (VariantMaterial variantMaterial in variant.Materials)
                    {
                        if (variantMaterial == null || string.IsNullOrWhiteSpace(variantMaterial.Name)) continue;
                        if (!baseMaterials.Any(m => m.Name == variantMaterial.Name))
                        {
                            error = $"Variant \"{name}\": material \"{variantMaterial.Name}\" does not exist on this cosmetic.";
                            return false;
                        }
                    }
                }

                foreach (VariantBaseMaterial baseMaterial in baseMaterials)
                {
                    VariantMaterial variantMaterial = variant.Materials?.FirstOrDefault(m => m != null && m.Name == baseMaterial.Name);
                    string diffuse = baseMaterial.Diffuse;
                    string mask = baseMaterial.Mask;
                    string normal = baseMaterial.Normal;
                    string specular = baseMaterial.Specular;

                    if (variantMaterial != null)
                    {
                        if (!TryResolveTexture(name, baseMaterial.Name, "Diffuse", variantMaterial.SelectedDiffuse, baseMaterial.Diffuse, textureSet, out diffuse, out error)) return false;
                        if (!TryResolveTexture(name, baseMaterial.Name, "Mask", variantMaterial.SelectedMask, baseMaterial.Mask, textureSet, out mask, out error)) return false;
                        if (!TryResolveTexture(name, baseMaterial.Name, "Normal", variantMaterial.SelectedNormal, baseMaterial.Normal, textureSet, out normal, out error)) return false;
                        if (!TryResolveTexture(name, baseMaterial.Name, "Specular", variantMaterial.SelectedSpecular, baseMaterial.Specular, textureSet, out specular, out error)) return false;
                    }

                    bool overridesMaterial = diffuse != baseMaterial.Diffuse || mask != baseMaterial.Mask ||
                                             normal != baseMaterial.Normal || specular != baseMaterial.Specular;
                    if (!overridesMaterial) continue;

                    string variantMaterialName = GetVariantMaterialName(baseMaterial.Name, i);
                    if (!IsValidAssetName(variantMaterialName))
                    {
                        error = $"Variant \"{name}\", material \"{baseMaterial.Name}\": the generated material asset name \"{variantMaterialName}\" is not valid.";
                        return false;
                    }
                    if (!usedAssetNames.Add(variantMaterialName))
                    {
                        error = $"Variant \"{name}\", material \"{baseMaterial.Name}\": the generated material asset name \"{variantMaterialName}\" conflicts with another material. Rename the material or the variant.";
                        return false;
                    }

                    resolved.Materials.Add(new ResolvedVariantMaterial
                    {
                        BaseMaterialName = baseMaterial.Name,
                        VariantMaterialName = variantMaterialName,
                        Diffuse = diffuse,
                        Mask = mask,
                        Normal = normal,
                        Specular = specular,
                        Swizzle = baseMaterial.Swizzle,
                        UseSkinBoostColor = baseMaterial.UseSkinBoostColor,
                        SbcRed = baseMaterial.SbcRed,
                        SbcGreen = baseMaterial.SbcGreen,
                        SbcBlue = baseMaterial.SbcBlue,
                        SbcAlpha = baseMaterial.SbcAlpha
                    });
                }

                if (resolved.Materials.Count == 0)
                {
                    error = $"Variant \"{name}\" does not change any texture of the base materials. Change at least one texture for a material or remove the variant.";
                    return false;
                }

                resolvedVariants.Add(resolved);
            }

            return true;
        }

        private static bool TryResolveTexture(string variantName, string materialName, string textureType, string selected, string baseTexture,
            HashSet<string> textureSet, out string resolved, out string error)
        {
            resolved = baseTexture;
            error = null;
            if (string.IsNullOrWhiteSpace(selected)) return true;
            selected = selected.Trim();
            if (!textureSet.Contains(selected))
            {
                error = $"Variant \"{variantName}\", material \"{materialName}\": {textureType} texture \"{selected}\" does not exist in the Textures folder.";
                return false;
            }
            resolved = selected;
            return true;
        }

        internal static bool CreateVariantMaterials(string contentFolderPath, string codename, IReadOnlyList<ResolvedVariant> variants,
            FnVersion fnVersion, EngineVersion uassetApiEngineVersion, string uePackagePath)
        {
            if (variants == null || variants.Count == 0) return true;
            try
            {
                string materialsPath = Path.Combine(contentFolderPath, "Materials");
                Directory.CreateDirectory(materialsPath);
                string fnTexturesPath = $"{uePackagePath}/{codename}/Textures/";

                foreach (ResolvedVariant variant in variants)
                {
                    foreach (ResolvedVariantMaterial material in variant.Materials)
                    {
                        string variantMaterialName = material.VariantMaterialName;
                        string uassetMaterialPath = Path.Combine(materialsPath, $"{variantMaterialName}.uasset");
                        string uexpMaterialPath = Path.Combine(materialsPath, $"{variantMaterialName}.uexp");

                        byte[] materialUassetBase64 = TemplateLoader.GetEmbeddedFile(fnVersion.Name, "CookedUeAssets", "MiNoSwizzle.uasset");
                        byte[] materialUexpBase64 = TemplateLoader.GetEmbeddedFile(fnVersion.Name, "CookedUeAssets", "MiNoSwizzle.uexp");
                        if (!fnVersion.ManuallySwizzleMaterials && material.Swizzle)
                        {
                            materialUassetBase64 = TemplateLoader.GetEmbeddedFile(fnVersion.Name, "CookedUeAssets", "MiSwizzle.uasset");
                            materialUexpBase64 = TemplateLoader.GetEmbeddedFile(fnVersion.Name, "CookedUeAssets", "MiSwizzle.uexp");
                        }
                        if (materialUassetBase64 == null || materialUexpBase64 == null)
                        {
                            Log.Error($"Could not load the material instance template for Fortnite version {fnVersion.Name}.");
                            return false;
                        }

                        File.WriteAllBytes(uassetMaterialPath, materialUassetBase64);
                        File.WriteAllBytes(uexpMaterialPath, materialUexpBase64);
                        Console.WriteLine($"Editing variant material {variantMaterialName} (style \"{variant.Name}\")");

                        var currentMi = new UAsset(uassetMaterialPath, uassetApiEngineVersion);
                        var miImportData = currentMi.Imports;
                        var miExportData = currentMi.Exports;
                        var miExport0 = (NormalExport)currentMi.Exports[0];

                        miImportData[fnVersion.DiffusePathIndex].ObjectName.Value.Value = Path.Combine(fnTexturesPath, material.Diffuse);
                        miImportData[fnVersion.DiffusePathIndex + 1].ObjectName.Value.Value = Path.Combine(fnTexturesPath, material.Mask);
                        miImportData[fnVersion.DiffusePathIndex + 2].ObjectName.Value.Value = Path.Combine(fnTexturesPath, material.Normal);
                        miImportData[fnVersion.DiffusePathIndex + 3].ObjectName.Value.Value = Path.Combine(fnTexturesPath, material.Specular);
                        miImportData[fnVersion.DiffuseNameIndex].ObjectName.Value.Value = material.Diffuse;
                        miImportData[fnVersion.DiffuseNameIndex + 1].ObjectName.Value.Value = material.Mask;
                        miImportData[fnVersion.DiffuseNameIndex + 2].ObjectName.Value.Value = material.Normal;
                        miImportData[fnVersion.DiffuseNameIndex + 3].ObjectName.Value.Value = material.Specular;
                        miExportData[0].ObjectName.Value.Value = variantMaterialName;

                        if (material.UseSkinBoostColor)
                        {
                            var vectorParamaterValues = (ArrayPropertyData)miExport0["VectorParameterValues"];
                            var vectorParamaterValues2 = (StructPropertyData)vectorParamaterValues.Value[0];
                            var parameterValue = (StructPropertyData)vectorParamaterValues2.Value[1];
                            var colors = (LinearColorPropertyData)parameterValue.Value[0];
                            colors.Value = new FLinearColor(material.SbcRed, material.SbcGreen, material.SbcBlue, material.SbcAlpha);
                        }

                        currentMi.Write(uassetMaterialPath);
                        Log.Success($"Successfully edited {variantMaterialName}.uasset and {variantMaterialName}.uexp");
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"An error occurred while creating the variant materials: {ex.Message}");
                return false;
            }
        }

        // useCharacterPartVariants: true for skins (FortCosmeticCharacterPartVariant with a new character part per mesh style),
        // false for pickaxes (FortCosmeticMeshVariant swapping the skeletal mesh).
        internal static bool ApplyVariantsToItemDefinition(string itemDefinitionUassetPath, IReadOnlyList<ResolvedVariant> variants,
            string uePackagePath, string codename, string itemDisplayName, string largeIcon, string smallIcon,
            EngineVersion uassetApiEngineVersion, bool useCharacterPartVariants = false)
        {
            if (variants == null || variants.Count == 0) return true;
            try
            {
                if (!File.Exists(itemDefinitionUassetPath))
                {
                    Log.Error($"Item definition \"{itemDefinitionUassetPath}\" was not found.");
                    return false;
                }

                var itemAsset = new UAsset(itemDefinitionUassetPath, uassetApiEngineVersion);

                List<ResolvedVariant> materialVariants = variants.Where(v => v != null && v.Mesh == null).ToList();
                List<ResolvedVariant> styleVariants = variants.Where(v => v != null && v.Mesh != null).ToList();
                string styleClassName = useCharacterPartVariants ? "FortCosmeticCharacterPartVariant" : "FortCosmeticMeshVariant";
                string styleChannelTag = useCharacterPartVariants ? VariantPartChannelTag : VariantMeshChannelTag;

                // UAssetAPI can only append to the name map before serialization starts; reserve every name used by the new properties.
                List<string> reservedNames = new()
                {
                    "ArrayProperty", "StructProperty", "BoolProperty", "NameProperty", "IntProperty", "ObjectProperty",
                    "SoftObjectProperty", "TextProperty", "None", "0", "Class", "/Script/CoreUObject", "FortCosmeticMaterialVariant",
                    "Default__FortCosmeticMaterialVariant",
                    "FortCosmeticMaterialVariant_0", "ItemVariants", "MaterialOptions", "MaterialVariantDef", "MaterialVariants",
                    "VariantMaterials", "MaterialToSwap", "ComponentToOverride", "CascadeMaterialName", "MaterialOverrideIndex",
                    "OverrideMaterial", "bStartUnlocked", "bIsDefault", "bHideIfNotOwned", "CustomizationVariantTag", "TagName",
                    "VariantName", "PreviewImage", "UnlockRequirements", "VariantChannelTag", "VariantChannelName", VariantChannelTag, VariantChannelName
                };
                if (styleVariants.Count > 0)
                {
                    reservedNames.AddRange(new[]
                    {
                        styleClassName, $"Default__{styleClassName}", $"{styleClassName}_{(materialVariants.Count > 0 ? 1 : 0)}", styleChannelTag, "1", "2", "3",
                        "VariantParts", "PartOptions", "PartVariantDef", "MeshOptions", "MeshVariantDef", "VariantMeshes", "MeshVariant", "MeshToSwap", "OverrideMesh"
                    });
                    for (int i = 1; i <= styleVariants.Count + 1; i++) reservedNames.Add($"{VariantOptionTagPrefix}{i}");
                }
                foreach (string reservedName in reservedNames)
                {
                    itemAsset.AddNameReference(FString.FromString(reservedName));
                }

                if (itemAsset.Exports.Count == 0 || itemAsset.Exports[0] is not NormalExport itemExport)
                {
                    Log.Error($"Item definition \"{Path.GetFileName(itemDefinitionUassetPath)}\" has no valid main export.");
                    return false;
                }

                int fortniteGameImportIndex = itemAsset.Imports.FindIndex(imp =>
                    imp.ClassName?.Value?.Value == "Package" && imp.ObjectName?.Value?.Value == "/Script/FortniteGame");
                if (fortniteGameImportIndex < 0)
                {
                    Log.Error($"Could not find the /Script/FortniteGame import in \"{Path.GetFileName(itemDefinitionUassetPath)}\".");
                    return false;
                }

                int itemExportIndex = itemAsset.Exports.IndexOf(itemExport);
                string mainPreviewIcon = !string.IsNullOrEmpty(largeIcon) ? largeIcon : (!string.IsNullOrEmpty(smallIcon) ? smallIcon : string.Empty);
                string mainPreviewPath = string.IsNullOrEmpty(mainPreviewIcon) ? null : $"{uePackagePath}/{codename}/Textures/{mainPreviewIcon}.{mainPreviewIcon}";
                List<int> variantExportIndexes = new();

                if (materialVariants.Count > 0)
                {
                    int variantClassImportIndex = itemAsset.Imports.Count;
                    itemAsset.Imports.Add(new Import(
                        FName.FromString(itemAsset, "/Script/CoreUObject"),
                        FName.FromString(itemAsset, "Class"),
                        FPackageIndex.FromImport(fortniteGameImportIndex),
                        FName.FromString(itemAsset, "FortCosmeticMaterialVariant"),
                        false));

                    // The cooked loader (event driven loader) cannot construct an export without a template. Native objects use the class default object as their template.
                    int variantTemplateImportIndex = itemAsset.Imports.Count;
                    itemAsset.Imports.Add(new Import(
                        FName.FromString(itemAsset, "/Script/FortniteGame"),
                        FName.FromString(itemAsset, "FortCosmeticMaterialVariant"),
                        FPackageIndex.FromImport(fortniteGameImportIndex),
                        FName.FromString(itemAsset, "Default__FortCosmeticMaterialVariant"),
                        false));

                    List<PropertyData> materialOptions = new()
                    {
                        BuildMaterialOption(itemAsset, itemDisplayName, true, "Cosmetics.Variant.Property.Mat1", mainPreviewPath, null, uePackagePath, codename)
                    };
                    for (int i = 0; i < materialVariants.Count; i++)
                    {
                        ResolvedVariant variant = materialVariants[i];
                        string previewIcon = !string.IsNullOrEmpty(variant.LargeIcon) ? variant.LargeIcon :
                            (!string.IsNullOrEmpty(variant.SmallIcon) ? variant.SmallIcon : mainPreviewIcon);
                        string previewPath = string.IsNullOrEmpty(previewIcon) ? null : $"{uePackagePath}/{codename}/Textures/{previewIcon}.{previewIcon}";
                        materialOptions.Add(BuildMaterialOption(itemAsset, variant.Name, false, $"Cosmetics.Variant.Property.Mat{i + 2}", previewPath, variant.Materials, uePackagePath, codename));
                    }

                    int variantExportIndex = itemAsset.Exports.Count;
                    var variantExport = new NormalExport(new List<PropertyData>
                    {
                        new ArrayPropertyData(FName.FromString(itemAsset, "MaterialOptions"))
                        {
                            ArrayType = FName.FromString(itemAsset, "StructProperty"),
                            DummyStruct = new StructPropertyData(FName.FromString(itemAsset, "MaterialOptions"), FName.FromString(itemAsset, "MaterialVariantDef")),
                            Value = materialOptions.ToArray()
                        },
                        MakeGameplayTag(itemAsset, "VariantChannelTag", VariantChannelTag),
                        MakeText(itemAsset, "VariantChannelName", VariantChannelName)
                    }, itemAsset, Array.Empty<byte>())
                    {
                        ObjectName = FName.FromString(itemAsset, "FortCosmeticMaterialVariant_0"),
                        OuterIndex = FPackageIndex.FromExport(itemExportIndex),
                        ClassIndex = FPackageIndex.FromImport(variantClassImportIndex),
                        SuperIndex = new FPackageIndex(0),
                        TemplateIndex = FPackageIndex.FromImport(variantTemplateImportIndex),
                        ObjectFlags = EObjectFlags.RF_Public | EObjectFlags.RF_Transactional,
                        // Same dependency layout as real Fortnite subobjects: class and template imports must be serialized before the object is created,
                        // and the outer item definition must exist before its subobject is created.
                        SerializationBeforeCreateDependencies = new List<FPackageIndex>
                        {
                            FPackageIndex.FromImport(variantClassImportIndex),
                            FPackageIndex.FromImport(variantTemplateImportIndex)
                        },
                        CreateBeforeCreateDependencies = new List<FPackageIndex>
                        {
                            FPackageIndex.FromExport(itemExportIndex)
                        }
                    };
                    itemAsset.Exports.Add(variantExport);

                    // The item definition references the variant subobject in ItemVariants, so the subobject must exist before the item definition is serialized.
                    itemExport.CreateBeforeSerializationDependencies.Add(FPackageIndex.FromExport(variantExportIndex));
                    variantExportIndexes.Add(variantExportIndex);
                }

                if (styleVariants.Count > 0)
                {
                    int variantClassImportIndex = itemAsset.Imports.Count;
                    itemAsset.Imports.Add(new Import(
                        FName.FromString(itemAsset, "/Script/CoreUObject"),
                        FName.FromString(itemAsset, "Class"),
                        FPackageIndex.FromImport(fortniteGameImportIndex),
                        FName.FromString(itemAsset, styleClassName),
                        false));

                    // Same template import as the material variant: the cooked loader needs the class default object to construct the subobject.
                    int variantTemplateImportIndex = itemAsset.Imports.Count;
                    itemAsset.Imports.Add(new Import(
                        FName.FromString(itemAsset, "/Script/FortniteGame"),
                        FName.FromString(itemAsset, styleClassName),
                        FPackageIndex.FromImport(fortniteGameImportIndex),
                        FName.FromString(itemAsset, $"Default__{styleClassName}"),
                        false));

                    List<PropertyData> styleOptions = new()
                    {
                        BuildStyleOption(itemAsset, itemDisplayName, true, $"{VariantOptionTagPrefix}1", mainPreviewPath, null, uePackagePath, codename, useCharacterPartVariants)
                    };
                    for (int i = 0; i < styleVariants.Count; i++)
                    {
                        ResolvedVariant variant = styleVariants[i];
                        string previewIcon = !string.IsNullOrEmpty(variant.LargeIcon) ? variant.LargeIcon :
                            (!string.IsNullOrEmpty(variant.SmallIcon) ? variant.SmallIcon : mainPreviewIcon);
                        string previewPath = string.IsNullOrEmpty(previewIcon) ? null : $"{uePackagePath}/{codename}/Textures/{previewIcon}.{previewIcon}";
                        styleOptions.Add(BuildStyleOption(itemAsset, variant.Name, false, $"{VariantOptionTagPrefix}{i + 2}", previewPath, variant.Mesh, uePackagePath, codename, useCharacterPartVariants));
                    }

                    string optionsPropertyName = useCharacterPartVariants ? "PartOptions" : "MeshOptions";
                    string optionStructName = useCharacterPartVariants ? "PartVariantDef" : "MeshVariantDef";
                    int variantExportIndex = itemAsset.Exports.Count;
                    var variantExport = new NormalExport(new List<PropertyData>
                    {
                        new ArrayPropertyData(FName.FromString(itemAsset, optionsPropertyName))
                        {
                            ArrayType = FName.FromString(itemAsset, "StructProperty"),
                            DummyStruct = new StructPropertyData(FName.FromString(itemAsset, optionsPropertyName), FName.FromString(itemAsset, optionStructName)),
                            Value = styleOptions.ToArray()
                        },
                        MakeGameplayTag(itemAsset, "VariantChannelTag", styleChannelTag),
                        MakeText(itemAsset, "VariantChannelName", VariantChannelName)
                    }, itemAsset, Array.Empty<byte>())
                    {
                        ObjectName = FName.FromString(itemAsset, $"{styleClassName}_{variantExportIndexes.Count}"),
                        OuterIndex = FPackageIndex.FromExport(itemExportIndex),
                        ClassIndex = FPackageIndex.FromImport(variantClassImportIndex),
                        SuperIndex = new FPackageIndex(0),
                        TemplateIndex = FPackageIndex.FromImport(variantTemplateImportIndex),
                        ObjectFlags = EObjectFlags.RF_Public | EObjectFlags.RF_Transactional,
                        SerializationBeforeCreateDependencies = new List<FPackageIndex>
                        {
                            FPackageIndex.FromImport(variantClassImportIndex),
                            FPackageIndex.FromImport(variantTemplateImportIndex)
                        },
                        CreateBeforeCreateDependencies = new List<FPackageIndex>
                        {
                            FPackageIndex.FromExport(itemExportIndex)
                        }
                    };
                    itemAsset.Exports.Add(variantExport);
                    itemExport.CreateBeforeSerializationDependencies.Add(FPackageIndex.FromExport(variantExportIndex));
                    variantExportIndexes.Add(variantExportIndex);
                }

                List<PropertyData> itemVariantValues = new();
                for (int i = 0; i < variantExportIndexes.Count; i++)
                {
                    itemVariantValues.Add(new ObjectPropertyData(FName.FromString(itemAsset, i.ToString())) { Value = FPackageIndex.FromExport(variantExportIndexes[i]) });
                }
                var itemVariants = new ArrayPropertyData(FName.FromString(itemAsset, "ItemVariants"))
                {
                    ArrayType = FName.FromString(itemAsset, "ObjectProperty"),
                    Value = itemVariantValues.ToArray()
                };
                int existingIndex = itemExport.Data.FindIndex(p => p.Name?.Value?.Value == "ItemVariants");
                if (existingIndex >= 0) itemExport.Data[existingIndex] = itemVariants;
                else itemExport.Data.Insert(Math.Min(1, itemExport.Data.Count), itemVariants);

                itemAsset.Write(itemDefinitionUassetPath);
                Log.Success($"Added {variants.Count} variant(s) to {Path.GetFileName(itemDefinitionUassetPath)}");
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"An error occurred while adding the variants to \"{Path.GetFileName(itemDefinitionUassetPath)}\": {ex.Message}");
                return false;
            }
        }

        private static StructPropertyData BuildMaterialOption(UAsset asset, string variantName, bool isDefault, string optionTag, string previewImagePath,
            List<ResolvedVariantMaterial> materials, string uePackagePath, string codename)
        {
            List<PropertyData> variantMaterials = new();
            if (materials != null)
            {
                foreach (ResolvedVariantMaterial material in materials)
                {
                    variantMaterials.Add(new StructPropertyData(FName.FromString(asset, "VariantMaterials"), FName.FromString(asset, "MaterialVariants"))
                    {
                        Value = new List<PropertyData>
                        {
                            MakeSoftObject(asset, "MaterialToSwap", $"{uePackagePath}/{codename}/Materials/{material.BaseMaterialName}.{material.BaseMaterialName}"),
                            new NamePropertyData(FName.FromString(asset, "ComponentToOverride")) { Value = FName.FromString(asset, "None") },
                            new NamePropertyData(FName.FromString(asset, "CascadeMaterialName")) { Value = FName.FromString(asset, "None") },
                            new IntPropertyData(FName.FromString(asset, "MaterialOverrideIndex")) { Value = 0 },
                            MakeSoftObject(asset, "OverrideMaterial", $"{uePackagePath}/{codename}/Materials/{material.VariantMaterialName}.{material.VariantMaterialName}")
                        }
                    });
                }
            }

            return new StructPropertyData(FName.FromString(asset, "MaterialOptions"), FName.FromString(asset, "MaterialVariantDef"))
            {
                Value = new List<PropertyData>
                {
                    new ArrayPropertyData(FName.FromString(asset, "VariantMaterials"))
                    {
                        ArrayType = FName.FromString(asset, "StructProperty"),
                        DummyStruct = new StructPropertyData(FName.FromString(asset, "VariantMaterials"), FName.FromString(asset, "MaterialVariants")),
                        Value = variantMaterials.ToArray()
                    },
                    new BoolPropertyData(FName.FromString(asset, "bStartUnlocked")) { Value = true },
                    new BoolPropertyData(FName.FromString(asset, "bIsDefault")) { Value = isDefault },
                    new BoolPropertyData(FName.FromString(asset, "bHideIfNotOwned")) { Value = false },
                    MakeGameplayTag(asset, "CustomizationVariantTag", optionTag),
                    MakeText(asset, "VariantName", variantName),
                    MakeSoftObject(asset, "PreviewImage", previewImagePath),
                    MakeText(asset, "UnlockRequirements", string.Empty, true)
                }
            };
        }

        // Builds one option of a mesh style channel: FPartVariantDef (skins, VariantParts = new character part) or FMeshVariantDef (pickaxes, VariantMeshes = mesh swap).
        private static StructPropertyData BuildStyleOption(UAsset asset, string variantName, bool isDefault, string optionTag, string previewImagePath,
            ResolvedVariantMesh mesh, string uePackagePath, string codename, bool characterPartVariant)
        {
            List<PropertyData> properties = new();
            if (characterPartVariant)
            {
                List<PropertyData> variantParts = new();
                if (mesh != null)
                {
                    variantParts.Add(MakeSoftObject(asset, "0", $"{uePackagePath}/{codename}/CharacterParts/{mesh.CharacterPartName}.{mesh.CharacterPartName}"));
                }
                properties.Add(new ArrayPropertyData(FName.FromString(asset, "VariantParts"))
                {
                    ArrayType = FName.FromString(asset, "SoftObjectProperty"),
                    Value = variantParts.ToArray()
                });
            }
            else
            {
                List<PropertyData> variantMeshes = new();
                if (mesh != null)
                {
                    variantMeshes.Add(new StructPropertyData(FName.FromString(asset, "VariantMeshes"), FName.FromString(asset, "MeshVariant"))
                    {
                        Value = new List<PropertyData>
                        {
                            MakeSoftObject(asset, "MeshToSwap", $"{uePackagePath}/{codename}/Meshes/SK_{codename}.SK_{codename}"),
                            new NamePropertyData(FName.FromString(asset, "ComponentToOverride")) { Value = FName.FromString(asset, "None") },
                            MakeSoftObject(asset, "OverrideMesh", $"{uePackagePath}/{codename}/Meshes/{mesh.MeshName}.{mesh.MeshName}")
                        }
                    });
                }
                properties.Add(new ArrayPropertyData(FName.FromString(asset, "VariantMeshes"))
                {
                    ArrayType = FName.FromString(asset, "StructProperty"),
                    DummyStruct = new StructPropertyData(FName.FromString(asset, "VariantMeshes"), FName.FromString(asset, "MeshVariant")),
                    Value = variantMeshes.ToArray()
                });
            }

            properties.Add(new BoolPropertyData(FName.FromString(asset, "bStartUnlocked")) { Value = true });
            properties.Add(new BoolPropertyData(FName.FromString(asset, "bIsDefault")) { Value = isDefault });
            properties.Add(new BoolPropertyData(FName.FromString(asset, "bHideIfNotOwned")) { Value = false });
            properties.Add(MakeGameplayTag(asset, "CustomizationVariantTag", optionTag));
            properties.Add(MakeText(asset, "VariantName", variantName));
            properties.Add(MakeSoftObject(asset, "PreviewImage", previewImagePath));
            properties.Add(MakeText(asset, "UnlockRequirements", string.Empty, true));

            string optionStructName = characterPartVariant ? "PartVariantDef" : "MeshVariantDef";
            return new StructPropertyData(FName.FromString(asset, characterPartVariant ? "PartOptions" : "MeshOptions"), FName.FromString(asset, optionStructName))
            {
                Value = properties
            };
        }

        // Creates one CustomCharacterPart asset per skin mesh style (same templates as SkinAssetCreator.CreateCharacterParts), pointing at the variant mesh.
        internal static bool CreateVariantCharacterParts(string contentFolderPath, string gender, string codename, IReadOnlyList<ResolvedVariant> variants,
            FnVersion fnVersion, EngineVersion uassetApiEngineVersion, string ueSkinsPackagePath)
        {
            if (variants == null || variants.Count == 0) return true;
            try
            {
                foreach (ResolvedVariant variant in variants)
                {
                    ResolvedVariantMesh mesh = variant?.Mesh;
                    if (mesh == null) continue;

                    string templateName = mesh.PartType switch
                    {
                        "Body" => $"CpBody{gender}",
                        "Head" => $"CpHead{gender}",
                        "Faceacc" => $"CpFaceAcc{gender}",
                        "Hat" => "CpHat",
                        "Charm" => "CpCharm",
                        _ => null
                    };
                    if (templateName == null)
                    {
                        Log.Error($"Variant \"{variant.Name}\": \"{mesh.PartType}\" is not a supported character part type for a variant mesh.");
                        return false;
                    }

                    byte[] uassetBytes = TemplateLoader.GetEmbeddedFile(fnVersion.Name, "CookedUeAssets", $"{templateName}.uasset");
                    byte[] uexpBytes = TemplateLoader.GetEmbeddedFile(fnVersion.Name, "CookedUeAssets", $"{templateName}.uexp");
                    if (uassetBytes == null || uexpBytes == null)
                    {
                        Log.Error($"Could not load the character part template \"{templateName}\" for Fortnite version {fnVersion.Name}.");
                        return false;
                    }

                    string characterPartsPath = Path.Combine(contentFolderPath, "CharacterParts");
                    Directory.CreateDirectory(characterPartsPath);
                    string uassetPath = Path.Combine(characterPartsPath, $"{mesh.CharacterPartName}.uasset");
                    string uexpPath = Path.Combine(characterPartsPath, $"{mesh.CharacterPartName}.uexp");
                    File.WriteAllBytes(uassetPath, uassetBytes);
                    File.WriteAllBytes(uexpPath, uexpBytes);
                    Console.WriteLine($"Editing variant character part {mesh.CharacterPartName} (style \"{variant.Name}\")");

                    var currentCp = new UAsset(uassetPath, uassetApiEngineVersion);
                    var cpExport0 = (NormalExport)currentCp.Exports[0];
                    var cpExport1 = (NormalExport)currentCp.Exports[1];
                    cpExport1.ObjectName.Value.Value = mesh.CharacterPartName;
                    if (mesh.PartType != "Hat")
                    {
                        string animBpPath;
                        if (mesh.PartType == "Head")
                        {
                            if (fnVersion.Name == "9.41") animBpPath = "/Game/Modding/Base_Head/Base_Head_Modding_AnimBP.Base_Head_Modding_AnimBP_C";
                            else animBpPath = "/Game/Base/Head/Skeleton/Base_Head_AnimBP.Base_Head_AnimBP_C";
                        }
                        else if (mesh.PartType == "Charm") animBpPath = "/Game/Accessories/FORT_Tails/Common/Fortnite_Base_Tail_AnimBP.Fortnite_Base_Tail_AnimBP_C";
                        else animBpPath = $"{ueSkinsPackagePath}/{codename}/Meshes/{mesh.MeshName}_AnimBP.{mesh.MeshName}_AnimBP_C";

                        var animBpData = (SoftObjectPropertyData)cpExport0["AnimClass"];
                        animBpData.Value.AssetPath.AssetName.Value.Value = animBpPath;
                        Console.WriteLine($"Changed the Animation Blueprint in {mesh.CharacterPartName} to {animBpPath}");
                    }
                    var skeletalMesh = (SoftObjectPropertyData)cpExport1["SkeletalMesh"];
                    skeletalMesh.Value.AssetPath.AssetName.Value.Value = $"{ueSkinsPackagePath}/{codename}/Meshes/{mesh.MeshName}.{mesh.MeshName}";
                    Console.WriteLine($"Changed the Mesh in {mesh.CharacterPartName} to {ueSkinsPackagePath}/{codename}/Meshes/{mesh.MeshName}.{mesh.MeshName}");

                    currentCp.Write(uassetPath);
                    Log.Success($"Successfully created variant character part {mesh.CharacterPartName}.uasset and {mesh.CharacterPartName}.uexp");
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"An error occurred while creating the variant character parts: {ex.Message}");
                return false;
            }
        }

        private static StructPropertyData MakeGameplayTag(UAsset asset, string propertyName, string tagName)
        {
            return new StructPropertyData(FName.FromString(asset, propertyName), FName.FromString(asset, "GameplayTag"))
            {
                Value = new List<PropertyData>
                {
                    new NamePropertyData(FName.FromString(asset, "TagName")) { Value = FName.FromString(asset, tagName) }
                }
            };
        }

        private static TextPropertyData MakeText(UAsset asset, string propertyName, string text, bool empty = false)
        {
            TextPropertyData property = new(FName.FromString(asset, propertyName));
            if (empty)
            {
                property.HistoryType = TextHistoryType.None;
                return property;
            }
            property.HistoryType = TextHistoryType.Base;
            property.Namespace = FString.FromString(string.Empty);
            property.Value = FString.FromString(Guid.NewGuid().ToString("N").ToUpper());
            property.CultureInvariantString = FString.FromString(text);
            return property;
        }

        private static SoftObjectPropertyData MakeSoftObject(UAsset asset, string propertyName, string assetPath)
        {
            FName fullPath = assetPath == null ? null : FName.FromString(asset, assetPath);
            FTopLevelAssetPath topLevelAssetPath = new(FName.FromString(asset, null), fullPath);
            return new SoftObjectPropertyData(FName.FromString(asset, propertyName))
            {
                Value = new FSoftObjectPath(topLevelAssetPath, new FString(null))
            };
        }
    }
}
