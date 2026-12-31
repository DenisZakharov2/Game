using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TimeMachine.Core;
using TimeMachine.Data;
using TimeMachine.Education;
using TimeMachine.Gameplay;
using TimeMachine.Quests;
using TimeMachine.UI;
using UnityEngine;

namespace TimeMachine.Tests.EditMode
{
    [TestFixture]
    public class TimeMachineEditModeTests
    {
        [TearDown]
        public void TearDown() => GameEventBus.ClearAllListeners();

        [Test]
        public void SafeAreaFitter_RejectsDegenerateSafeArea_AndKeepsValidCutoutInsets()
        {
            SafeAreaFitter.ComputeSafeAreaAnchors(new Rect(0f, 0f, 0f, 0f), 1080, 2400, out Vector2 min, out Vector2 max);
            Assert.AreEqual(Vector2.zero, min, "Пустой safeArea не должен сворачивать UI");
            Assert.AreEqual(Vector2.one, max, "Пустой safeArea должен давать полноэкранные якоря");

            SafeAreaFitter.ComputeSafeAreaAnchors(new Rect(0f, 0f, 1080f, 100f), 1080, 2400, out min, out max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max, "Аномально маленький safeArea должен игнорироваться");

            SafeAreaFitter.ComputeSafeAreaAnchors(new Rect(0f, 120f, 1080f, 2240f), 1080, 2400, out min, out max);
            Assert.AreEqual(0f, min.x, 1e-4f);
            Assert.AreEqual(0.05f, min.y, 1e-4f);
            Assert.AreEqual(1f, max.x, 1e-4f);
            Assert.AreEqual(2360f / 2400f, max.y, 1e-4f);
        }

        [Test]
        public void AnswerNormalizer_NormalizesNumbersUnitsAndYo()
        {
            Assert.AreEqual("150", AnswerNormalizer.Normalize("150 м", "numberWithUnit"));
            Assert.AreEqual("150", AnswerNormalizer.Normalize("150 метров", "numberWithUnit"));
            Assert.AreEqual("150", AnswerNormalizer.Normalize("сто пятьдесят", "numberWithUnit"));
            Assert.AreEqual("завершен", AnswerNormalizer.Normalize("Завершён", "text"));
        }

        [Test]
        public void TaskEngine_EvaluatesAllSixAnswerModes_WithoutPenalties()
        {
            var state = new GameState(GameState.CreateNewDefaultState());
            state.AddXp(100);
            var engine = new TaskEngine(state);

            // 1. numberWithUnit
            var numTask = new TaskData
            {
                id = "T-MATH-01",
                answerType = "numberWithUnit",
                correctAnswer = "150 м",
                acceptedVariants = new[] { "150 м", "150", "150 метров", "сто пятьдесят" }
            };
            Assert.IsFalse(engine.Evaluate(numTask, "15000 см", 0, false).isCorrect);
            Assert.AreEqual(100, state.Data.totalXp, "Очки XP не должны уменьшаться при ошибке!");
            Assert.IsTrue(engine.Evaluate(numTask, "150 метров", 1, false).isCorrect);

            // 2. text (including ё -> е normalization)
            var textTask = new TaskData
            {
                id = "T-TEXT-TEST",
                answerType = "text",
                correctAnswer = "завершён"
            };
            Assert.IsTrue(engine.Evaluate(textTask, "Завершен", 0, false).isCorrect);
            Assert.IsFalse(engine.Evaluate(textTask, "начат", 0, false).isCorrect);

            // 3. choice (full option text or leading letter)
            var choiceTask = new TaskData
            {
                id = "T-CHOICE-TEST",
                answerType = "choice",
                correctAnswer = "А) Верный вариант",
                options = new[] { "А) Верный вариант", "Б) Неверный вариант" }
            };
            Assert.IsTrue(engine.Evaluate(choiceTask, "А) Верный вариант", 0, false).isCorrect);
            Assert.IsTrue(engine.Evaluate(choiceTask, "а", 0, false).isCorrect);
            Assert.IsFalse(engine.Evaluate(choiceTask, "Б", 0, false).isCorrect);

            // 4. sequence
            var seqTask = new TaskData
            {
                id = "T-SEQ-TEST",
                answerType = "sequence",
                correctAnswer = "1, 2, 3, 4"
            };
            Assert.IsTrue(engine.Evaluate(seqTask, "1, 2, 3, 4", 0, false).isCorrect);
            Assert.IsTrue(engine.Evaluate(seqTask, "1-2-3-4", 0, false).isCorrect);
            Assert.IsFalse(engine.Evaluate(seqTask, "4, 3, 2, 1", 0, false).isCorrect);

            // 5. stress (case-sensitive stressed vowel)
            var stressTask = new TaskData
            {
                id = "T-STRESS-TEST",
                answerType = "stress",
                correctAnswer = "квартАл"
            };
            Assert.IsTrue(engine.Evaluate(stressTask, "квартАл", 0, false).isCorrect);
            Assert.IsFalse(engine.Evaluate(stressTask, "квАртал", 0, false).isCorrect);

            // 6. wordAssembly (hyphens and spaces ignored)
            var wordTask = new TaskData
            {
                id = "T-WORD-TEST",
                answerType = "wordAssembly",
                correctAnswer = "пере-ул-ок"
            };
            Assert.IsTrue(engine.Evaluate(wordTask, "пере-ул-ок", 0, false).isCorrect);
            Assert.IsTrue(engine.Evaluate(wordTask, "переулок", 0, false).isCorrect);
            Assert.IsFalse(engine.Evaluate(wordTask, "ул-пере-ок", 0, false).isCorrect);

            Assert.AreEqual(100, state.Data.totalXp, "TaskEngine.Evaluate не должен штрафовать XP ни в одном режиме.");
        }

        [Test]
        public void LoreJournal_BlocksCardsWithoutVerifiedSourceUrl()
        {
            var db = new ContentDatabase();
            db.LoadFromJsonStrings(
                "{\"tasks\":[]}",
                "{\"templates\":[]}",
                "{\"loreCards\":[" +
                "{\"id\":\"LORE-OK\",\"title\":\"Мост\",\"sourceUrl\":\"https://mostotrest-spb.ru\"}," +
                "{\"id\":\"LORE-BAD\",\"title\":\"Без источника\",\"sourceUrl\":\"\"}" +
                "]}",
                "{\"quests\":[]}");

            var state = new GameState(GameState.CreateNewDefaultState());
            var journal = new LoreJournal(db, state);

            Assert.IsTrue(journal.TryUnlockCard("LORE-OK"));
            Assert.IsFalse(journal.TryUnlockCard("LORE-BAD"));
        }

        [Test]
        public void SaveSystem_RoundTripsSaveDataV1()
        {
            string dir = Path.Combine(Path.GetTempPath(), $"tm_save_test_{Guid.NewGuid():N}");
            var saveSys = new SaveSystem(dir);
            try
            {
                var data = GameState.CreateNewDefaultState();
                data.totalXp = 450;
                data.currentEra = "1950";
                Assert.IsTrue(saveSys.Save(data), "Сохранение должно возвращать true");

                var loaded = saveSys.LoadOrCreateDefault();
                Assert.AreEqual(450, loaded.totalXp);
                Assert.AreEqual("1950", loaded.currentEra);
            }
            finally
            {
                saveSys.DeleteSave();
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        [Test]
        public void TaskDialogPresenter_ExtractSequenceToken_ParsesLeadingStepNumber()
        {
            Assert.AreEqual("1", TaskDialogPresenter.ExtractSequenceToken("1) Найти знак компаса"));
            Assert.AreEqual("2", TaskDialogPresenter.ExtractSequenceToken("2) Вынуть камень"));
            Assert.AreEqual("Нет ведущего номера", TaskDialogPresenter.ExtractSequenceToken("Нет ведущего номера"));
            Assert.AreEqual(string.Empty, TaskDialogPresenter.ExtractSequenceToken(""));
        }

        [Test]
        public void GameData_AllRussianTemplatesHaveExplicitCorrectAnswers()
        {
            var db = new ContentDatabase();
            db.LoadFromResources();

            var russian = db.AllTemplates
                .Where(t => t.id.StartsWith("TPL-RUS-", System.StringComparison.Ordinal))
                .OrderBy(t => t.id)
                .ToList();

            Assert.AreEqual(10, russian.Count, "Ожидалось ровно 10 русских шаблонов TPL-RUS-01..10");

            foreach (var tpl in russian)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(tpl.correctAnswer), $"Шаблон {tpl.id} без correctAnswer");
                Assert.AreNotEqual(tpl.formula, tpl.correctAnswer, $"Шаблон {tpl.id} использует формулу как ответ");
            }
        }

        [Test]
        public void TaskGenerator_AllRussianTemplates_ProduceExplicitNonFormulaAnswers()
        {
            var db = new ContentDatabase();
            db.LoadFromResources();
            var generator = new TaskGenerator();

            var russian = db.AllTemplates
                .Where(t => t.id.StartsWith("TPL-RUS-", StringComparison.Ordinal))
                .OrderBy(t => t.id)
                .ToList();

            Assert.AreEqual(10, russian.Count);
            foreach (var tpl in russian)
            {
                var inst = generator.GenerateFromTemplate(tpl, 42);
                Assert.IsNotNull(inst, $"Не удалось сгенерировать задачу из {tpl.id}");
                Assert.AreEqual(tpl.correctAnswer, inst.correctAnswer, $"Ответ {tpl.id} должен совпадать с correctAnswer");
                Assert.AreNotEqual(tpl.formula, inst.correctAnswer, $"Ответ {tpl.id} не должен быть формулой");
            }

            Assert.IsTrue(db.TryGetTemplate("TPL-RUS-10", out TemplateData tpl10));
            Assert.AreEqual("text", tpl10.answerType);
            Assert.AreEqual("е", tpl10.correctAnswer);
        }

        [Test]
        public void QuestRunner_BlocksLockedAndUnknownQuests_WithoutPollutingState()
        {
            var db = new ContentDatabase();
            db.LoadFromResources();
            var state = new GameState(GameState.CreateNewDefaultState());
            var runner = new QuestRunner(db, state, new InventorySystem(state), new LoreJournal(db, state), null);
            runner.Initialize();

            int questCountBefore = state.Data.quests.Count;

            Assert.IsFalse(runner.IsQuestOpen("Q-02"));
            Assert.IsFalse(runner.TryStartQuest("Q-02"), "Locked квест Q-02 нельзя запускать");
            Assert.IsFalse(runner.CompleteQuest("Q-02"), "Locked квест Q-02 нельзя завершать");

            Assert.IsFalse(runner.IsQuestOpen("Q-UNKNOWN-99"));
            Assert.IsFalse(runner.TryStartQuest("Q-UNKNOWN-99"), "Неизвестный квест нельзя запускать");
            Assert.IsFalse(runner.CompleteQuest("Q-UNKNOWN-99"), "Неизвестный квест нельзя завершать");

            Assert.AreEqual(questCountBefore, state.Data.quests.Count,
                "Отклонённые запросы не должны добавлять записи в state.Data.quests");
        }

        [Test]
        public void AssemblyWorkbenchPresenter_OnDestroy_UnsubscribesFromController()
        {
            var controllerGo = new GameObject("TestAssemblyController");
            var presenterGo = new GameObject("TestWorkbenchPresenter");
            try
            {
                var controller = controllerGo.AddComponent<AssemblyPuzzleController>();
                var presenter = presenterGo.AddComponent<AssemblyWorkbenchPresenter>();
                presenter.BindController(controller);

                var onDestroy = typeof(AssemblyWorkbenchPresenter).GetMethod(
                    "OnDestroy",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(onDestroy, "AssemblyWorkbenchPresenter должен иметь OnDestroy");
                onDestroy.Invoke(presenter, null);

                var stateField = typeof(AssemblyPuzzleController).GetField(
                    "OnAssemblyStateUpdated",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var feedbackField = typeof(AssemblyPuzzleController).GetField(
                    "OnAssemblyFeedbackMessage",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(stateField, "Поле события OnAssemblyStateUpdated должно существовать");
                Assert.IsNotNull(feedbackField, "Поле события OnAssemblyFeedbackMessage должно существовать");

                Assert.IsNull(stateField?.GetValue(controller), "OnAssemblyStateUpdated должен быть отписан в OnDestroy");
                Assert.IsNull(feedbackField?.GetValue(controller), "OnAssemblyFeedbackMessage должен быть отписан в OnDestroy");
            }
            finally
            {
                if (presenterGo != null) UnityEngine.Object.DestroyImmediate(presenterGo);
                if (controllerGo != null) UnityEngine.Object.DestroyImmediate(controllerGo);
            }
        }
    }
}
