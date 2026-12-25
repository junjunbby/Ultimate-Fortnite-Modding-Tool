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

    internal sealed class ResolvedVariant
    {
        public string Name { get; set; } = string.Empty;
        public string SmallIcon { get; set; } = string.Empty;
        public string LargeIcon { get; set; } = string.Empty;
        public List<ResolvedVariantMaterial> Materials { get; set; } = new();
    }

    internal static class VariantAssetCreator
    {
        internal const string VariantChannelTag = "Cosmetics.Variant.Channel.Material";
        internal const string VariantChannelName = "Style";

        private static readonly Regex ValidAssetNameRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);

        internal static string GetVariantMaterialName(string baseMaterialName, int variantIndex) => $"{baseMaterialName}_V{variantIndex + 1}";

        private static bool IsValidAssetName(string name) => !string.IsNullOrEmpty(name) && name.Length <= 200 && ValidAssetNameRegex.IsMatch(name);

        internal static bool TryResolveVariants(IReadOnlyList<CosmeticVariant> variants, IReadOnlyList<VariantBaseMaterial> baseMaterials,
            IReadOnlyList<string> availableTextures, out List<ResolvedVariant> resolvedVariants, out string error)
        {
            resolvedVariants = new List<ResolvedVariant>();
            error = null;
            if (variants == null || variants.Count == 0) return true;

            if (baseMaterials == null || baseMaterials.Count == 0)
            {
                error = "Cannot export variants: the cosmetic has no materials.";
                return false;
            }

            HashSet<string> textureSet = new(availableTextures ?? Array.Empty<string>(), StringComparer.Ordinal);
            HashSet<string> usedAssetNames = new(StringComparer.OrdinalIgnoreCase);
            foreach (VariantBaseMaterial baseMaterial in baseMaterials)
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

                ResolvedVariant resolved = new() { Name = name, SmallIcon = smallIcon, LargeIcon = largeIcon };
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

        internal static bool ApplyVariantsToItemDefinition(string itemDefinitionUassetPath, IReadOnlyList<ResolvedVariant> variants,
            string uePackagePath, string codename, string itemDisplayName, string largeIcon, string smallIcon,
            EngineVersion uassetApiEngineVersion)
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

                // UAssetAPI can only append to the name map before serialization starts; reserve every name used by the new properties.
                string[] reservedNames =
                {
                    "ArrayProperty", "StructProperty", "BoolProperty", "NameProperty", "IntProperty", "ObjectProperty",
                    "SoftObjectProperty", "TextProperty", "None", "0", "Class", "/Script/CoreUObject", "FortCosmeticMaterialVariant",
                    "Default__FortCosmeticMaterialVariant",
                    "FortCosmeticMaterialVariant_0", "ItemVariants", "MaterialOptions", "MaterialVariantDef", "MaterialVariants",
                    "VariantMaterials", "MaterialToSwap", "ComponentToOverride", "CascadeMaterialName", "MaterialOverrideIndex",
                    "OverrideMaterial", "bStartUnlocked", "bIsDefault", "bHideIfNotOwned", "CustomizationVariantTag", "TagName",
                    "VariantName", "PreviewImage", "UnlockRequirements", "VariantChannelTag", "VariantChannelName", VariantChannelTag, VariantChannelName
                };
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

                string mainPreviewIcon = !string.IsNullOrEmpty(largeIcon) ? largeIcon : (!string.IsNullOrEmpty(smallIcon) ? smallIcon : string.Empty);
                string mainPreviewPath = string.IsNullOrEmpty(mainPreviewIcon) ? null : $"{uePackagePath}/{codename}/Textures/{mainPreviewIcon}.{mainPreviewIcon}";

                List<PropertyData> materialOptions = new()
                {
                    BuildMaterialOption(itemAsset, itemDisplayName, true, "Cosmetics.Variant.Property.Mat1", mainPreviewPath, null, uePackagePath, codename)
                };
                for (int i = 0; i < variants.Count; i++)
                {
                    ResolvedVariant variant = variants[i];
                    string previewIcon = !string.IsNullOrEmpty(variant.LargeIcon) ? variant.LargeIcon :
                        (!string.IsNullOrEmpty(variant.SmallIcon) ? variant.SmallIcon : mainPreviewIcon);
                    string previewPath = string.IsNullOrEmpty(previewIcon) ? null : $"{uePackagePath}/{codename}/Textures/{previewIcon}.{previewIcon}";
                    materialOptions.Add(BuildMaterialOption(itemAsset, variant.Name, false, $"Cosmetics.Variant.Property.Mat{i + 2}", previewPath, variant.Materials, uePackagePath, codename));
                }

                int itemExportIndex = itemAsset.Exports.IndexOf(itemExport);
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

                var itemVariants = new ArrayPropertyData(FName.FromString(itemAsset, "ItemVariants"))
                {
                    ArrayType = FName.FromString(itemAsset, "ObjectProperty"),
                    Value = new PropertyData[]
                    {
                        new ObjectPropertyData(FName.FromString(itemAsset, "0")) { Value = FPackageIndex.FromExport(variantExportIndex) }
                    }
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
