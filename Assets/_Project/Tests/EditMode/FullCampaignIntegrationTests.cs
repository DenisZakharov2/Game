using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using TimeMachine.Core;
using TimeMachine.Data;
using TimeMachine.Education;
using TimeMachine.Gameplay;
using TimeMachine.Quests;
using TimeMachine.UI;

namespace TimeMachine.Tests.EditMode
{
    [TestFixture]
    public class FullCampaignIntegrationTests
    {
        [TearDown]
        public void TearDown() => GameEventBus.ClearAllListeners();

        [Test]
        public void FullCampaign_Q01_To_Q24_CompletesChain_Grants2220Xp_AndVerifiesAllLore()
        {
            var db = new ContentDatabase();
            db.LoadFromResources();

            var state = new GameState(GameState.CreateNewDefaultState());
            var inventory = new InventorySystem(state);
            var loreJournal = new LoreJournal(db, state);
            string saveDir = Path.Combine(Path.GetTempPath(), $"tm_campaign_{Guid.NewGuid():N}");
            var saveSystem = new SaveSystem(saveDir);
            try
            {
                var runner = new QuestRunner(db, state, inventory, loreJournal, saveSystem);
                runner.Initialize();

                for (int i = 1; i <= 24; i++)
                {
                    string qId = i < 10 ? $"Q-0{i}" : $"Q-{i}";
                    Assert.IsTrue(runner.TryStartQuest(qId), $"Не удалось запустить {qId}");
                    Assert.IsTrue(runner.CompleteQuest(qId), $"Не удалось завершить {qId}");
                }

                Assert.AreEqual(2220, state.Data.totalXp);
                Assert.AreEqual(25, state.Data.unlockedLoreIds.Count);
                Assert.IsTrue(state.Data.isStoryCompleted);
            }
            finally
            {
                saveSystem.DeleteSave();
                try { Directory.Delete(saveDir, true); } catch { }
            }
        }

        [Test]
        public void AssemblyPuzzle_Chapter3_EnforcesBlueprintSequence_AndBuildsZarya7()
        {
            var go = new GameObject("TestAssembly");
            var puzzle = go.AddComponent<AssemblyPuzzleController>();
            var state = new GameState(GameState.CreateNewDefaultState());
            var inventory = new InventorySystem(state);
            puzzle.BindSystems(state, inventory, null, null);

            // Wrong order rejected without penalty
            Assert.IsFalse(puzzle.TryPlacePart(0, GameConstants.ItemIds.PartQuartzStabilizer));

            // Correct sequence SLOT-01 .. SLOT-05
            Assert.IsTrue(puzzle.TryPlacePart(0, GameConstants.ItemIds.PartChronoCore));
            Assert.IsTrue(puzzle.TryPlacePart(1, GameConstants.ItemIds.PartMicrowaveMotor));
            GameEventBus.RaiseTaskCompleted("T-MATH-11", true);
            Assert.IsTrue(puzzle.TryPlacePart(2, GameConstants.ItemIds.PartMagneticCoil));
            Assert.IsTrue(puzzle.TryPlacePart(3, GameConstants.ItemIds.PartCapacitorBlock));
            GameEventBus.RaiseTaskCompleted("T-RUS-11", true);
            Assert.IsTrue(puzzle.TryPlacePart(4, GameConstants.ItemIds.PartQuartzStabilizer));

            Assert.IsTrue(puzzle.IsFullyAssembled);
            Assert.AreEqual(3000, puzzle.GetInstalledMassGrams());
            Assert.IsTrue(inventory.HasItem(GameConstants.ItemIds.Zarya7Assembled));
            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void EraSwitcher_Switches2027To1950AndBack_KeepingAnchorsAlwaysActive()
        {
            var root = new GameObject("EraRoot");
            var anchors = new GameObject("Layer_Anchors");
            var l2027 = new GameObject("Layer_2027");
            var l1950 = new GameObject("Layer_1950");

            var switcher = root.AddComponent<EraSwitcher>();
            switcher.ConfigureContainers(anchors, l2027, l1950);

            var state = new GameState(GameState.CreateNewDefaultState());
            var inventory = new InventorySystem(state);
            switcher.BindSystems(state, inventory, null);

            // Blocked before Zarya-7 assembly
            Assert.IsFalse(switcher.TrySwitchEra(EraLayerId.Era1950));
            Assert.IsTrue(anchors.activeSelf);
            Assert.IsTrue(l2027.activeSelf);

            // Allowed after Zarya-7 assembly
            state.Data.isZarya7Assembled = true;
            Assert.IsTrue(switcher.TrySwitchEra(EraLayerId.Era1950));
            Assert.IsTrue(anchors.activeSelf);
            Assert.IsFalse(l2027.activeSelf);
            Assert.IsTrue(l1950.activeSelf);

            // Return to 2027
            Assert.IsTrue(switcher.TrySwitchEra(EraLayerId.Era2027));
            Assert.IsTrue(anchors.activeSelf);
            Assert.IsTrue(l2027.activeSelf);
            Assert.IsFalse(l1950.activeSelf);

            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(anchors);
            UnityEngine.Object.DestroyImmediate(l2027);
            UnityEngine.Object.DestroyImmediate(l1950);
        }

        [Test]
        public void FreeRoam_TemplatesAndSkillTree_WorkAfterCampaignCompletion()
        {
            var db = new ContentDatabase();
            db.LoadFromResources();
            var state = new GameState(GameState.CreateNewDefaultState());
            state.AddXp(1200);

            Assert.IsTrue(state.TryUpgradeSkill(SkillBranch.Knowledge, 100));
            Assert.IsTrue(state.TryUpgradeSkill(SkillBranch.Knowledge, 100));
            Assert.IsTrue(state.TryUpgradeSkill(SkillBranch.Knowledge, 100));
            Assert.AreEqual(3, state.GetSkillLevel(SkillBranch.Knowledge));

            var go = new GameObject("TestFreeRoam");
            var freeRoam = go.AddComponent<FreeRoamController>();
            freeRoam.BindSystems(state, db, new LoreJournal(db, state), new TaskGenerator(), null);
            freeRoam.ActivateFreeRoam();

            Assert.IsTrue(freeRoam.TryStartMathPracticeTask(out GeneratedTaskInstance mathTask));
            Assert.IsNotNull(mathTask);
            Assert.IsFalse(string.IsNullOrWhiteSpace(mathTask.correctAnswer), "Сгенерированная math-задача должна иметь ответ");
            Assert.IsTrue(freeRoam.TryStartRussianPracticeTask(out GeneratedTaskInstance rusTask));
            Assert.IsNotNull(rusTask);
            Assert.IsFalse(string.IsNullOrWhiteSpace(rusTask.correctAnswer), "Сгенерированная rus-задача должна иметь ответ");

            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void GameBootstrap_OnDestroy_UnsubscribesInteractableEvents()
        {
            int vSyncBefore = QualitySettings.vSyncCount;
            var workbenchGo = new GameObject("TestWorkbenchInteractable");
            var interactable = workbenchGo.AddComponent<InteractableObject>();
            var idField = typeof(InteractableObject).GetField("interactionId", BindingFlags.NonPublic | BindingFlags.Instance);
            idField?.SetValue(interactable, "INT_Workbench");

            var bootstrapGo = new GameObject("TestBootstrapUnsub");
            var bootstrap = bootstrapGo.AddComponent<GameBootstrap>();
            try
            {
                typeof(GameBootstrap)
                    .GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(bootstrap, null);

                var eventField = typeof(InteractableObject).GetField("OnInteracted", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(eventField?.GetValue(interactable), "Awake должен подписаться на INT_Workbench");

                var onDestroy = typeof(GameBootstrap).GetMethod("OnDestroy", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(onDestroy, "GameBootstrap должен иметь OnDestroy");
                onDestroy.Invoke(bootstrap, null);
                Assert.IsNull(eventField?.GetValue(interactable), "OnDestroy должен отписаться от INT_Workbench");
            }
            finally
            {
                if (bootstrapGo != null) UnityEngine.Object.DestroyImmediate(bootstrapGo);
                if (workbenchGo != null) UnityEngine.Object.DestroyImmediate(workbenchGo);
                QualitySettings.vSyncCount = vSyncBefore;
                string dataPath = Application.persistentDataPath;
                foreach (var file in new[] { "save_v1.json", "save_v1.json.bak" })
                {
                    var path = Path.Combine(dataPath, file);
                    if (File.Exists(path)) File.Delete(path);
                }
            }
        }

        [Test]
        public void TaskDialog_T_RUS07_SequenceOptionLabels_ResolveToOrdinals()
        {
            var db = new ContentDatabase();
            db.LoadFromResources();

            Assert.IsTrue(db.TryGetTask("T-RUS-07", out TaskData task));
            var labels = string.Join(", ", task.options.Select(o => TaskDialogPresenter.ExtractSequenceToken(o)));
            Assert.AreEqual("1, 2, 3, 4", labels, "Маркеры шагов опций T-RUS-07 должны разбираться в \"1, 2, 3, 4\"");

            var state = new GameState(GameState.CreateNewDefaultState());
            var evaluation = new TaskEngine(state).Evaluate(task, labels, 0, false);
            Assert.IsTrue(evaluation.isCorrect, "Собранная последовательность \"1, 2, 3, 4\" должна приниматься TaskEngine");

            Assert.IsTrue(db.TryGetTemplate("TPL-RUS-07", out TemplateData tpl));
            Assert.AreEqual("2", tpl.correctAnswer);
            Assert.AreNotEqual(tpl.formula, tpl.correctAnswer,
                "TPL-RUS-07 должен иметь явный correctAnswer, а не формулу");
        }

        [Test]
        public void Quest_Q01_StaysActiveUntilAllItsTasksAreSolved()
        {
            int vSyncBefore = QualitySettings.vSyncCount;
            var go = new GameObject("TestBootstrap");
            var bootstrap = go.AddComponent<GameBootstrap>();
            try
            {
                typeof(GameBootstrap)
                    .GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(bootstrap, null);

                var stateField = typeof(GameBootstrap)
                    .GetField("_gameState", BindingFlags.NonPublic | BindingFlags.Instance);
                var state = stateField.GetValue(bootstrap) as GameState;

                int xpBefore = state.Data.totalXp;

                state.Data.attempts.Add(new AttemptRecord { taskId = "T-RUS-01", isCorrect = true });
                GameEventBus.RaiseTaskCompleted("T-RUS-01", true);
                Assert.AreEqual(xpBefore, state.Data.totalXp,
                    "Q-01 не должен завершаться после решения только одного из двух заданий");

                state.Data.attempts.Add(new AttemptRecord { taskId = "T-MATH-01", isCorrect = true });
                GameEventBus.RaiseTaskCompleted("T-MATH-01", true);
                Assert.AreEqual(xpBefore + 50, state.Data.totalXp,
                    "Q-01 должен начислить XP только после решения всех своих заданий");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                QualitySettings.vSyncCount = vSyncBefore;
                string dataPath = Application.persistentDataPath;
                foreach (var file in new[] { "save_v1.json", "save_v1.json.bak" })
                {
                    var path = System.IO.Path.Combine(dataPath, file);
                    if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                }
            }
        }
    }
}
