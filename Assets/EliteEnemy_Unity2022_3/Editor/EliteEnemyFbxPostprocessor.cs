using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class EliteEnemyFbxPostprocessor : AssetPostprocessor
{
    private bool IsEliteEnemy =>
        assetPath.EndsWith("character_unity_fixed.fbx", StringComparison.OrdinalIgnoreCase);

    private void OnPreprocessModel()
    {
        if (!IsEliteEnemy) return;

        var importer = (ModelImporter)assetImporter;
        importer.globalScale = 1.0f;
        importer.useFileScale = true;
        importer.importAnimation = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importBlendShapes = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.addCollider = false;
        importer.isReadable = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

        var sourceClips = importer.defaultClipAnimations;
        if (sourceClips == null || sourceClips.Length == 0)
            sourceClips = importer.clipAnimations;

        var clips = new List<ModelImporterClipAnimation>();
        foreach (var source in sourceClips)
        {
            var clipName = ResolveClipName(source.takeName, source.name);
            if (clipName == null) continue;

            source.name = clipName;
            source.loopTime = clipName == "Idle";
            source.loopPose = clipName == "Idle";
            source.lockRootHeightY = true;
            source.lockRootPositionXZ = true;
            source.lockRootRotation = true;
            source.keepOriginalPositionY = true;
            source.keepOriginalPositionXZ = true;
            source.keepOriginalOrientation = true;

            if (clipName == "Attack")
            {
                source.events = new[]
                {
                    new AnimationEvent
                    {
                        functionName = "Fire",
                        time = 0.5f,
                        stringParameter = "FirePoint"
                    }
                };
            }
            else
            {
                source.events = Array.Empty<AnimationEvent>();
            }

            clips.Add(source);
        }

        if (clips.Count > 0)
            importer.clipAnimations = clips.ToArray();
    }

    private static string ResolveClipName(string takeName, string currentName)
    {
        var text = (takeName + " " + currentName).ToLowerInvariant();
        if (text.Contains("idle")) return "Idle";
        if (text.Contains("gethit")) return "GetHit";
        if (text.Contains("attack")) return "Attack";
        return null;
    }
}
