// Author: Clement PERSYN

using NUnit.Framework;
using Talleyrand.ProjectWindow.Editor;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Tests.EditMode
{
    public sealed class ProjectWindowStateTests
    {
        [Test]
        public void DefaultState_LeavesContentDrawerAndAlterationsDisabledByDefault()
        {
            var freshState = new ProjectWindowStateData();

            Assert.IsFalse(freshState.EnableContentDrawerMode, "Content Drawer mode must be opt-in so teammates keep a stock Project window.");
            Assert.IsFalse(freshState.ShowTypeStripes, "Asset type stripes must default to off on fresh installs.");
            Assert.AreEqual(1.0f, freshState.FolderTreeScale, 0.001f, "Folder tree scale must default to 100% stock Unity.");
        }

        [Test]
        public void RecordRecentGuid_MovesExistingItemToFront_WithoutDuplicates()
        {
            var state = new ProjectWindowStateData();

            Assert.IsTrue(state.RecordRecentGuid("guid-a"));
            Assert.IsTrue(state.RecordRecentGuid("guid-b"));
            Assert.IsTrue(state.RecordRecentGuid("guid-c"));
            Assert.IsFalse(state.RecordRecentGuid("guid-c"), "Re-recording the head is a no-op.");
            Assert.IsTrue(state.RecordRecentGuid("guid-a"));

            CollectionAssert.AreEqual(new[] { "guid-a", "guid-c", "guid-b" }, state.RecentFileGuids);
        }

        [Test]
        public void RecordRecentGuid_EnforcesMaxRecentFilesCap()
        {
            var state = new ProjectWindowStateData();
            for (int i = 0; i < ProjectWindowStateData.MaxRecentFiles + 10; i++)
            {
                state.RecordRecentGuid($"guid-{i:D3}");
            }

            Assert.AreEqual(ProjectWindowStateData.MaxRecentFiles, state.RecentFileGuids.Count);
            Assert.AreEqual($"guid-{ProjectWindowStateData.MaxRecentFiles + 9:D3}", state.RecentFileGuids[0]);
        }

        [Test]
        public void RecentHistory_DoesNotBumpVisualRevision()
        {
            var state = new ProjectWindowStateData();
            int before = state.Revision;

            state.RecordRecentGuid("guid-a");
            state.RemoveRecentGuid("guid-a");
            state.ClearRecents();

            Assert.AreEqual(before, state.Revision, "Selection history must not invalidate the Project window decoration cache.");
        }

        [Test]
        public void Favorites_ToggleAndSet_AreIdempotent_AndBumpRevisionOnlyOnChange()
        {
            var state = new ProjectWindowStateData();

            Assert.IsTrue(state.ToggleFavorite("g1"));
            Assert.IsTrue(state.IsFavorite("g1"));

            int revision = state.Revision;
            state.SetFavorite("g1", true);
            Assert.AreEqual(revision, state.Revision, "Setting an already-favorite item must be a no-op.");

            Assert.IsFalse(state.ToggleFavorite("g1"));
            Assert.IsFalse(state.IsFavorite("g1"));
            Assert.Greater(state.Revision, revision);
        }

        [Test]
        public void FolderColor_SetGetReset_AndSurvivesJsonRoundTrip()
        {
            var state = new ProjectWindowStateData();
            const string guid = "folder-guid";

            Assert.IsFalse(state.TryGetFolderColor(guid, out _));

            var blue = new Color32(0x3D, 0x8B, 0xD9, 0xFF);
            state.SetFolderColor(guid, blue);
            Assert.IsTrue(state.TryGetFolderColor(guid, out Color applied));
            Assert.AreEqual((Color)blue, applied);

            var reloaded = JsonUtility.FromJson<ProjectWindowStateData>(JsonUtility.ToJson(state));
            Assert.IsTrue(reloaded.TryGetFolderColor(guid, out Color reloadedColor));
            Assert.AreEqual(applied, reloadedColor);

            state.SetFolderColor(guid, null);
            Assert.IsFalse(state.TryGetFolderColor(guid, out _));
        }

        [Test]
        public void FolderTreeScale_ClampsToBounds_AndBumpsRevisionOnChange()
        {
            var state = new ProjectWindowStateData();
            int initialRevision = state.Revision;

            state.FolderTreeScale = 2.5f;
            Assert.AreEqual(ProjectWindowStateData.MaxFolderTreeScale, state.FolderTreeScale, 0.001f);
            Assert.Greater(state.Revision, initialRevision);

            int afterMaxRevision = state.Revision;
            state.FolderTreeScale = 0.4f;
            Assert.AreEqual(ProjectWindowStateData.MinFolderTreeScale, state.FolderTreeScale, 0.001f);
            Assert.Greater(state.Revision, afterMaxRevision);
        }

        [Test]
        public void SaveDrawerRect_PersistsValidGeometry_AndIgnoresTinyRects()
        {
            var state = new ProjectWindowStateData();
            Assert.IsFalse(state.TryGetSavedDrawerRect(out _));

            state.SaveDrawerRect(new Rect(10f, 20f, 100f, 80f));
            Assert.IsFalse(state.TryGetSavedDrawerRect(out _), "Degenerate window sizes must be ignored.");

            var valid = new Rect(40f, 680f, 1600f, 380f);
            state.SaveDrawerRect(valid);
            state.ProjectGridSize = 82;
            state.ProjectDirectoriesWidth = 245f;
            state.LastActiveFolderPath = "Assets/Test";
            state.LastActiveFolderGuid = "3c6748838b1a02c4fa87061ba217ba1f";

            var reloaded = JsonUtility.FromJson<ProjectWindowStateData>(JsonUtility.ToJson(state));
            Assert.IsTrue(reloaded.TryGetSavedDrawerRect(out Rect restored));
            Assert.AreEqual(valid, restored);
            Assert.AreEqual(82, reloaded.ProjectGridSize);
            Assert.AreEqual(245f, reloaded.ProjectDirectoriesWidth, 0.001f);
            Assert.AreEqual("Assets/Test", reloaded.LastActiveFolderPath);
            Assert.AreEqual("3c6748838b1a02c4fa87061ba217ba1f", reloaded.LastActiveFolderGuid);
        }

        [Test]
        public void CategoryColor_OverrideAndReset()
        {
            var state = new ProjectWindowStateData();
            Color defaultPrefab = ProjectWindowStateData.GetDefaultCategoryColor(AssetCategory.Prefab);

            Assert.AreEqual(defaultPrefab, state.GetCategoryColor(AssetCategory.Prefab));
            Assert.IsFalse(state.HasCategoryOverride(AssetCategory.Prefab));

            state.SetCategoryColor(AssetCategory.Prefab, Color.red);
            Assert.IsTrue(state.HasCategoryOverride(AssetCategory.Prefab));
            Assert.AreEqual(Color.red, state.GetCategoryColor(AssetCategory.Prefab));

            state.SetCategoryColor(AssetCategory.Prefab, null);
            Assert.AreEqual(defaultPrefab, state.GetCategoryColor(AssetCategory.Prefab));
        }

        // AssetCategory est internal : on passe par int pour garder une signature de test publique (CS0051).
        [TestCase("Assets/Characters/Hero.prefab", (int)AssetCategory.Prefab)]
        [TestCase("Assets/Scenes/Main.unity", (int)AssetCategory.Scene)]
        [TestCase("Assets/Code/Player.cs", (int)AssetCategory.Script)]
        [TestCase("Assets/Art/Hero.PNG", (int)AssetCategory.Texture)]
        [TestCase("Assets/Art/Hero.fbx", (int)AssetCategory.Model)]
        [TestCase("Assets/Audio/Jump.wav", (int)AssetCategory.Audio)]
        [TestCase("Assets/Anim/Run.anim", (int)AssetCategory.Animation)]
        [TestCase("Assets/Readme.txt", (int)AssetCategory.Other)]
        public void Categorize_ByExtension(string path, int expected)
        {
            Assert.AreEqual((AssetCategory)expected, ProjectWindowItemDecorator.Categorize(path));
        }
    }
}
