using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TimeMachine.Data;
using TimeMachine.Education;
using TimeMachine.Gameplay;
using TimeMachine.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TimeMachine.Tests.EditMode
{
    [TestFixture]
    public class PracticeTaskDialogWiringTests
    {
        [Test]
        public void GenerateFromTemplate_FillsAnswerTypeAndOptions()
        {
            var choiceTemplate = new TemplateData
            {
                id = "T-CHOICE-01",
                subject = "Математика",
                fgosTopic = "Деление с остатком",
                answerType = "choice",
                correctAnswer = "7"
            };

            var first = new TaskGenerator().GenerateFromTemplate(choiceTemplate, 42);
            var second = new TaskGenerator().GenerateFromTemplate(choiceTemplate, 42);

            Assert.IsNotNull(first);
            Assert.AreEqual("T-CHOICE-01", first.templateId);
            Assert.AreEqual("Математика", first.subject);
            Assert.AreEqual("Деление с остатком", first.fgosTopic);
            Assert.AreEqual("7", first.correctAnswer);
            Assert.IsFalse(string.IsNullOrWhiteSpace(first.questionText), "Текст вопроса должен быть заполнен");
            Assert.AreEqual("choice", first.answerType, "answerType берётся из TemplateData");

            Assert.IsNotNull(first.options, "options не должен быть null");
            Assert.AreEqual(4, first.options.Length, "Для choice формируется 4 варианта");
            Assert.IsTrue(first.options.All(o => !string.IsNullOrWhiteSpace(o)), "Все варианты непустые");
            Assert.AreEqual(4, first.options.Distinct().Count(), "Варианты различны");
            Assert.AreEqual(1, first.options.Count(o => o == "7"), "Правильный ответ встречается ровно один раз");
            CollectionAssert.AreEqual(first.options, second.options, "Повторный вызов с тем же входом даёт идентичные options");

            var sequenceTemplate = new TemplateData
            {
                id = "T-SEQ-01",
                subject = "Русский язык",
                fgosTopic = "Порядок действий",
                answerType = "sequence",
                correctAnswer = "12 15 18"
            };
            var sequence = new TaskGenerator().GenerateFromTemplate(sequenceTemplate, 7);
            Assert.AreEqual("sequence", sequence.answerType);
            Assert.IsNotNull(sequence.options);
            Assert.AreEqual(0, sequence.options.Length, "Для sequence options — пустой массив");

            foreach (var answerType in new[] { "text", "numberWithUnit", "stress" })
            {
                var template = new TemplateData
                {
                    id = "T-" + answerType + "-01",
                    subject = "Русский язык",
                    fgosTopic = "Тема",
                    answerType = answerType,
                    correctAnswer = "150"
                };
                var instance = new TaskGenerator().GenerateFromTemplate(template, 11);
                Assert.IsNotNull(instance);
                Assert.AreEqual(answerType, instance.answerType, "answerType совпадает с TemplateData.answerType");
                Assert.IsNotNull(instance.options);
                Assert.AreEqual(0, instance.options.Length, "Для " + answerType + " options — пустой массив");
            }

            var nullTypeTemplate = new TemplateData
            {
                id = "T-NULL-TYPE-01",
                subject = "Окружающий мир",
                fgosTopic = "Тема",
                answerType = null,
                correctAnswer = "Москва"
            };
            var nullType = new TaskGenerator().GenerateFromTemplate(nullTypeTemplate, 3);
            Assert.AreEqual(string.Empty, nullType.answerType, "При null answerType заполняется пустой строкой");
            Assert.IsNotNull(nullType.options);
            Assert.AreEqual(0, nullType.options.Length);

            var explicitTemplate = new TemplateData
            {
                id = "T-EXPLICIT-01",
                subject = "Математика",
                fgosTopic = "Порядок действий",
                answerType = "choice",
                correctAnswer = "7",
                options = new[] { "5", "7", "9", "11" }
            };
            var withExplicit = new TaskGenerator().GenerateFromTemplate(explicitTemplate, 5);
            CollectionAssert.AreEqual(new[] { "5", "7", "9", "11" }, withExplicit.options,
                "Явные options из TemplateData имеют приоритет");
        }

        [Test]
        public void OnPracticeTaskGenerated_OpensTaskDialog_WithAnswerTypeAndOptions()
        {
            var controllerGo = new GameObject("TestFreeRoamController");
            var presenterGo = new GameObject("TestTaskDialogPresenter");
            var rootGo = new GameObject("TestTaskDialogRoot");
            try
            {
                var presenter = presenterGo.AddComponent<TaskDialogPresenter>();
                var optionButtons = new Button[4];
                for (int i = 0; i < optionButtons.Length; i++)
                {
                    var buttonGo = new GameObject("TestOptionButton_" + i);
                    buttonGo.transform.SetParent(presenterGo.transform, false);
                    optionButtons[i] = buttonGo.AddComponent<Button>();
                }

                var rootPanelField = typeof(TaskDialogPresenter).GetField(
                    "rootPanel", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(rootPanelField, "TaskDialogPresenter должен иметь поле rootPanel");
                rootPanelField.SetValue(presenter, rootGo);

                var optionButtonsField = typeof(TaskDialogPresenter).GetField(
                    "optionButtons", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(optionButtonsField, "TaskDialogPresenter должен иметь поле optionButtons");
                optionButtonsField.SetValue(presenter, optionButtons);

                presenter.BindSystems(null, null, null, null);

                var controller = controllerGo.AddComponent<FreeRoamController>();
                var db = new ContentDatabase();
                db.LoadFromJsonStrings(
                    "{\"tasks\":[]}",
                    "{\"templates\":[{\"id\":\"TPL-MATH-01\",\"subject\":\"Математика\",\"fgosTopic\":\"Деление с остатком\",\"answerType\":\"choice\",\"correctAnswer\":\"7\",\"options\":[\"5\",\"7\",\"9\",\"11\"]}]}",
                    "{\"loreCards\":[]}",
                    "{\"quests\":[]}");
                controller.BindSystems(null, db, null, new TaskGenerator(), null);

                int openedCount = 0;
                Action<GeneratedTaskInstance> handler = instance =>
                {
                    openedCount++;
                    presenter.OpenTask(instance);
                };
                controller.OnPracticeTaskGenerated += handler;
                try
                {
                    Assert.IsTrue(controller.TryStartMathPracticeTask(out GeneratedTaskInstance instance),
                        "Генерация практической задачи должна успешно опубликовать OnPracticeTaskGenerated");
                    Assert.IsNotNull(instance);
                    Assert.AreEqual(1, openedCount, "На одно событие OnPracticeTaskGenerated диалог открывается ровно 1 раз");
                    Assert.IsTrue(rootGo.activeSelf, "Диалог должен открыться");

                    var currentTaskField = typeof(TaskDialogPresenter).GetField(
                        "_currentTask", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.IsNotNull(currentTaskField, "TaskDialogPresenter должен хранить текущую задачу");
                    var current = (TaskData)currentTaskField.GetValue(presenter);
                    Assert.IsNotNull(current, "Открытая задача должна быть сохранена в TaskDialogPresenter");
                    Assert.AreEqual(instance.questionText, current.questionText, "questionText перенесён без потерь");
                    Assert.AreEqual("choice", current.answerType, "answerType перенесён без потерь");
                    Assert.AreEqual(instance.correctAnswer, current.correctAnswer, "correctAnswer перенесён без потерь");
                    CollectionAssert.AreEqual(new[] { "5", "7", "9", "11" }, current.options,
                        "options перенесены без потерь и в исходном порядке");
                    Assert.AreEqual(4, optionButtons.Count(b => b.gameObject.activeSelf),
                        "Для choice отображаются все элементы options");

                    var onOptionClicked = typeof(TaskDialogPresenter).GetMethod(
                        "OnOptionClicked", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.IsNotNull(onOptionClicked, "TaskDialogPresenter должен обрабатывать выбор варианта");
                    onOptionClicked.Invoke(presenter, new object[] { 1 });
                    Assert.IsFalse(rootGo.activeSelf, "Выбор правильного варианта должен приниматься и закрывать диалог");

                    foreach (var answerType in new[] { "wordAssembly", "sequence", "numberWithUnit", "text", "stress" })
                    {
                        var modeTask = new GeneratedTaskInstance
                        {
                            templateId = "T-" + answerType,
                            subject = "Русский язык",
                            fgosTopic = "Тема",
                            questionText = "Вопрос " + answerType,
                            correctAnswer = "1",
                            answerType = answerType,
                            options = answerType == "wordAssembly" ? new[] { "пере", "ул", "ок" } : new string[0]
                        };
                        Assert.DoesNotThrow(() => presenter.OpenTask(modeTask),
                            "Открытие диалога для " + answerType + " не должно выбрасывать исключение");
                        Assert.IsTrue(rootGo.activeSelf, "Диалог должен открываться для " + answerType);
                        var modeCurrent = (TaskData)currentTaskField.GetValue(presenter);
                        Assert.AreEqual(answerType, modeCurrent.answerType);
                        Assert.IsNotNull(modeCurrent.options, "options нормализуется в массив без null");
                    }

                    var emptyOptionsTask = new GeneratedTaskInstance
                    {
                        templateId = "T-SEQ-EMPTY",
                        subject = "Русский язык",
                        fgosTopic = "Порядок действий",
                        questionText = "Расставь шаги",
                        correctAnswer = "1, 2",
                        answerType = "sequence",
                        options = null
                    };
                    Assert.DoesNotThrow(() => presenter.OpenTask(emptyOptionsTask),
                        "Пустой options не должен ломать открытие диалога");
                    Assert.IsTrue(rootGo.activeSelf, "Диалог открывается и при пустом options");
                    Assert.AreEqual(0, ((TaskData)currentTaskField.GetValue(presenter)).options.Length);
                    Assert.AreEqual("1", TaskDialogPresenter.ExtractSequenceToken("1) Найти знак компаса"),
                        "ExtractSequenceToken сохраняет поведение разбора шага последовательности");
                }
                finally
                {
                    controller.OnPracticeTaskGenerated -= handler;
                }
            }
            finally
            {
                if (controllerGo != null) UnityEngine.Object.DestroyImmediate(controllerGo);
                if (presenterGo != null) UnityEngine.Object.DestroyImmediate(presenterGo);
                if (rootGo != null) UnityEngine.Object.DestroyImmediate(rootGo);
            }
        }

        [Test]
        public void BindAllSystems_SubscribesToOnPracticeTaskGenerated_WithoutDuplicates()
        {
            var bootstrapGo = new GameObject("TestGameBootstrap");
            bootstrapGo.SetActive(false);
            var freeRoamGo = new GameObject("TestFreeRoamController2");
            freeRoamGo.SetActive(false);
            var secondFreeRoamGo = new GameObject("TestFreeRoamController3");
            secondFreeRoamGo.SetActive(false);
            var presenterGo = new GameObject("TestTaskDialogPresenter2");
            presenterGo.SetActive(false);
            var rootGo = new GameObject("TestTaskDialogRoot2");
            rootGo.SetActive(false);
            try
            {
                var bootstrap = bootstrapGo.AddComponent<GameBootstrap>();
                var controller = freeRoamGo.AddComponent<FreeRoamController>();
                var secondController = secondFreeRoamGo.AddComponent<FreeRoamController>();
                var presenter = presenterGo.AddComponent<TaskDialogPresenter>();

                var rootPanelField = typeof(TaskDialogPresenter).GetField(
                    "rootPanel", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(rootPanelField, "TaskDialogPresenter должен иметь поле rootPanel");
                rootPanelField.SetValue(presenter, rootGo);

                bootstrap.SetSceneControllers(
                    null, null, null, null, null, null, null, null, controller);
                bootstrap.SetUiPresenters(null, presenter, null, null, null, null);

                var bindAllSystems = typeof(GameBootstrap).GetMethod(
                    "BindAllSystems", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(bindAllSystems, "GameBootstrap.BindAllSystems должен существовать");
                bindAllSystems.Invoke(bootstrap, null);
                bindAllSystems.Invoke(bootstrap, null);

                var eventField = typeof(FreeRoamController).GetField(
                    "OnPracticeTaskGenerated", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(eventField, "У FreeRoamController должно быть событие OnPracticeTaskGenerated");
                var subscribers = (Delegate)eventField.GetValue(controller);
                Assert.IsNotNull(subscribers, "BindAllSystems должен подписать UI на OnPracticeTaskGenerated");
                Assert.AreEqual(1, subscribers.GetInvocationList().Length,
                    "Повторный BindAllSystems не должен создавать вторую подписку");

                var instance = new GeneratedTaskInstance
                {
                    templateId = "T-WIRING-01",
                    subject = "Математика",
                    fgosTopic = "Деление с остатком",
                    questionText = "Сколько будет 21 : 3?",
                    correctAnswer = "7",
                    answerType = "choice",
                    options = new[] { "5", "7", "9", "11" }
                };
                subscribers.DynamicInvoke(instance);
                Assert.IsTrue(rootGo.activeSelf, "Событие OnPracticeTaskGenerated должно открыть диалог");
                var currentTaskField = typeof(TaskDialogPresenter).GetField(
                    "_currentTask", BindingFlags.Instance | BindingFlags.NonPublic);
                var current = (TaskData)currentTaskField.GetValue(presenter);
                Assert.IsNotNull(current, "Обработчик должен передать задачу в TaskDialogPresenter");
                Assert.AreEqual(instance.questionText, current.questionText, "Текст вопроса передан без потерь");

                bootstrap.SetSceneControllers(
                    null, null, null, null, null, null, null, null, secondController);
                bindAllSystems.Invoke(bootstrap, null);
                bindAllSystems.Invoke(bootstrap, null);
                Assert.IsNull(eventField.GetValue(controller),
                    "Старый контроллер должен быть отписан при перепривязке");
                var secondSubscribers = (Delegate)eventField.GetValue(secondController);
                Assert.IsNotNull(secondSubscribers);
                Assert.AreEqual(1, secondSubscribers.GetInvocationList().Length,
                    "Новый контроллер получает ровно одну подписку");

                bootstrap.SetSceneControllers(
                    null, null, null, null, null, null, null, null, null);
                Assert.DoesNotThrow(() => bindAllSystems.Invoke(bootstrap, null));
                Assert.IsNull(eventField.GetValue(secondController),
                    "При перепривязке к null подписка снимается");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bootstrapGo);
                UnityEngine.Object.DestroyImmediate(freeRoamGo);
                UnityEngine.Object.DestroyImmediate(secondFreeRoamGo);
                UnityEngine.Object.DestroyImmediate(presenterGo);
                UnityEngine.Object.DestroyImmediate(rootGo);
            }
        }

        [Test]
        public void PublicApi_ExistingMembers_Preserved()
        {
            Assert.IsNotNull(typeof(TaskGenerator).GetMethod(
                "GenerateFromTemplate", new[] { typeof(TemplateData), typeof(int) }),
                "TaskGenerator.GenerateFromTemplate(TemplateData, int) должен сохраниться");
            Assert.IsNotNull(typeof(FreeRoamController).GetMethod(
                "BindSystems",
                new[]
                {
                    typeof(GameState), typeof(ContentDatabase), typeof(LoreJournal),
                    typeof(TaskGenerator), typeof(SaveSystem)
                }),
                "FreeRoamController.BindSystems должен сохраниться");
            Assert.IsNotNull(typeof(FreeRoamController).GetMethod("TryStartMathPracticeTask"),
                "FreeRoamController.TryStartMathPracticeTask должен сохраниться");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod("OpenTask", new[] { typeof(TaskData) }),
                "TaskDialogPresenter.OpenTask(TaskData) должен сохраниться");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod("OpenTask", new[] { typeof(GeneratedTaskInstance) }),
                "TaskDialogPresenter.OpenTask(GeneratedTaskInstance) должен существовать");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod("ConfigureUiReferences"),
                "TaskDialogPresenter.ConfigureUiReferences должен сохраниться");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod("BindSystems"),
                "TaskDialogPresenter.BindSystems должен сохраниться");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod("OpenTaskById"),
                "TaskDialogPresenter.OpenTaskById должен сохраниться");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod("SubmitCurrentAnswer"),
                "TaskDialogPresenter.SubmitCurrentAnswer должен сохраниться");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod("CloseDialog"),
                "TaskDialogPresenter.CloseDialog должен сохраниться");
            Assert.IsNotNull(typeof(TaskDialogPresenter).GetMethod(
                "ExtractSequenceToken", BindingFlags.Public | BindingFlags.Static),
                "TaskDialogPresenter.ExtractSequenceToken должен сохраниться");
            Assert.IsNotNull(typeof(GameBootstrap).GetMethod(
                "BindAllSystems", BindingFlags.Instance | BindingFlags.NonPublic),
                "GameBootstrap.BindAllSystems должен сохраниться");
        }
    }
}
