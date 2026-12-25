# «Машина времени. Спасаем будущее в прошлом»

Образовательная мобильная 3D-игра для учащихся 4 классов (ФГОС НОО), посвященная истории и краеведению Санкт-Петербурга (район Большая Охта).

## 📌 Основные параметры
- **Движок:** Unity 6 (6000.x LTS)
- **Рендер-пайплайн:** Universal Render Pipeline (URP) Forward
- **Целевая платформа:** Android 8.0+ (API 26–36), 100% Offline
- **Ориентация:** Строго портретная (Portrait 9:16, 1080×2400)
- **Репозиторий:** `https://github.com/DenisZakharov2/Game` (ветка `main`)

## 🎮 Ключевые механики
- Линейный сюжет из 24 квестов с путешествиями во времени (2027 ↔ 1950 гг.).
- Сборка прибора «Заря-7».
- Интерактивные учебные карточки (математика и русский язык).
- Исторический лор и краеведческие справки с первоисточниками.
- Система спутников (друзья, собака Барни, кот Жулик).
- Режим свободного исследования (Free-roam) после сюжета.

## 🚀 Запуск и сборка
1. Откройте проект в **Unity 6 (6000.x LTS)**.
2. Убедитесь, что установлены пакеты **URP**, **Input System**, **AI Navigation** и **TextMeshPro**.
3. Для запуска EditMode-тестов откройте окно `Window → General → Test Runner`.
4. Для сборки под Android выберите профиль `File → Build Profiles → Android` и нажмите **Build**.

### Сборка из командной строки (headless)
```bash
UNITY=/home/anony/Unity/Hub/Editor/6000.6.11f1/Editor/Unity
PROJECT="/run/media/anony/Новый том/Личное/Проект Игра/Game"

# EditMode-тесты
"$UNITY" -batchmode -nographics -projectPath "$PROJECT" \
  -runTests -testPlatform EditMode -testResults /tmp/editmode.xml -logFile /tmp/tests.log

# Пересборка сцены и UI (Scene_Okhta_DualEra)
"$UNITY" -batchmode -nographics -quit -projectPath "$PROJECT" \
  -executeMethod TimeMachine.Editor.HeadlessCloudBuildRunner.PopulateActiveSceneIfEmpty

# Android APK (IL2CPP, ARM64, OpenGL ES 3, портрет 9:16)
"$UNITY" -batchmode -nographics -quit -projectPath "$PROJECT" \
  -executeMethod TimeMachine.Editor.HeadlessCloudBuildRunner.BuildAndroidApkFromCloud
# Результат: Builds/Android/TimeMachine_Okhta.apk
```
Сцена `Scene_Okhta_DualEra` автоматически наполняется грейбоксом, менеджерами, персонажами и портретным UI при сборке
(класс `HeadlessCloudBuildRunner`). Для Android-сборки в редакторе должен быть установлен модуль **Android Build Support**
(SDK/NDK/OpenJDK).

### Release-подпись и офлайн-режим
- Постобработчик `AndroidReleaseBuildPostprocessor` автоматически подписывает release-APK ключом из
  `/run/media/anony/Новый том/Личное/Проект Игра/Keys/keystore.properties` и удаляет разрешение
  `android.permission.INTERNET` из итогового манифеста (игра работает офлайн).
- Параметры keystore можно переопределить переменными окружения `TM_ANDROID_KEYSTORE`,
  `TM_ANDROID_KEYSTORE_PASS`, `TM_ANDROID_KEYALIAS`, `TM_ANDROID_KEYALIAS_PASS`.
- Файлы `Keys/keystore.properties` и `*.keystore` не входят в git — храните их отдельно и делайте резервную копию.
- **Важно:** Unity Android Tools не принимает пути с кириллицей/пробелами (например, текущий путь на внешнем диске).
  Для Android-сборки используйте ASCII-путь без пробелов (временную копию проекта, например `/home/anony/tm_android_build`).

## 📁 Структура проекта
- `Assets/_Project/Scripts/Core` — базовые менеджеры, шина событий, сохранения.
- `Assets/_Project/Scripts/Data` — сериализация JSON-данных и локализация.
- `Assets/_Project/Scripts/Gameplay` — контроллеры игрока, камеры, аудио и спутников.
- `Assets/_Project/Scripts/Education` — движок задач ФГОС и нормализатор ответов.
- `Assets/_Project/Scripts/Quests` — квестовые цепочки и трекеры.
- `Assets/_Project/Scripts/UI` — интерфейс, адаптация SafeArea и презентеры окон.
