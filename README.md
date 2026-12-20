<h1 align="center">
  <img src="Assets/_RedCub/Art/Launcher/legacy.png" width="52" height="52" align="absmiddle" alt="">
  RedCub
</h1>

<p align="center">
  <strong>Цветовая головоломка для Android</strong><br>
  Один свайп сдвигает все плитки на поле 5 × 5. Собирайте пары одного цвета<br>
  и оставляйте место для следующих двух плиток из очереди.
</p>

<p align="center">
  <a href="https://greedval-us.github.io/RedCub/"><strong>Страница игры</strong></a> ·
  <a href="#правила">Правила</a> ·
  <a href="#четыре-режима">Режимы</a> ·
  <a href="#запуск-в-unity">Запуск в Unity</a> ·
  <a href="#сборка-для-android">Сборка для Android</a>
</p>

<p align="center">
  <a href="docs/screenshots/flow.png"><img src="docs/screenshots/flow.png" width="24%" alt="Поток. Синие 1 и 2 стоят рядом в третьем ряду."></a>
  <a href="docs/screenshots/cascade.png"><img src="docs/screenshots/cascade.png" width="24%" alt="Каскад. У двух из четырёх красных блоков уже есть трещины."></a>
  <a href="docs/screenshots/spectrum.png"><img src="docs/screenshots/spectrum.png" width="24%" alt="Спектр. Цветная линия отделяет последний столбец."></a>
  <a href="docs/screenshots/orders.png"><img src="docs/screenshots/orders.png" width="24%" alt="Заказы. Нужно собрать по две синие и жёлтые пары."></a>
</p>

На [странице игры](https://greedval-us.github.io/RedCub/) можно переключать режимы и разбирать ходы по снимкам. Для просмотра без интернета откройте `docs/index.html` в локальной копии проекта.

## Правила

Посмотрите на первый снимок. Свайп влево соединит две жёлтые единицы во втором ряду. В третьем ряду синяя единица встретится с синей двойкой. Обе исчезнут и принесут **100 очков**.

| Столкновение одного цвета | Что произойдёт |
| --- | --- |
| **1 + 1** | Появится двойка. До следующего свайпа она больше не соединится с другой плиткой. |
| **1 + 2** | Обе плитки исчезнут. Две такие пары за первый ход принесут 400 очков. |
| **2 + 2** | Останется красный блок. Его можно сдвигать во всех режимах, а разрушать только в «Каскаде». |

Кнопка **«Подсказка»** показывает направление и ожидаемые очки. Ход остаётся за вами. Партия заканчивается, когда ни один из четырёх сдвигов уже не меняет поле.

## Четыре режима

| Режим | Как набрать больше очков |
| --- | --- |
| [Поток](docs/screenshots/flow.png) | Собирайте пары несколько ходов подряд. Множитель серии растёт до ×5. |
| [Каскад](docs/screenshots/cascade.png) | Собирайте пары у красных блоков. После двух попаданий блок разрушается и задевает соседние. |
| [Спектр](docs/screenshots/spectrum.png) | Плитка меняет цвет при пересечении линии. Над полем видны цвета для этого и следующего хода. |
| [Заказы](docs/screenshots/orders.png) | Соберите по две пары каждого указанного цвета. Закройте оба заказа одним ходом и получите ещё 400 очков. |

У каждого режима своя партия и свой рекорд. Можно переключаться между ними и продолжать с места остановки. В настройках можно выбрать язык устройства или один из четырёх языков игры — русский, английский, испанский и бразильский португальский. Там же можно настроить звук и уменьшить движение.

## Запуск в Unity

1. Установите **Unity 6000.5.5f1** с модулем **Android Build Support**, включая SDK, NDK и OpenJDK.
2. Откройте корень репозитория в Unity Hub и дождитесь импорта пакетов из [манифеста](Packages/manifest.json).
3. Откройте [RedCubProduction.unity](Assets/_RedCub/Scenes/RedCubProduction.unity) и нажмите **Play**. Двигайте плитки мышью или стрелками. **Esc** открывает паузу.

Сцена и графика уже подготовлены. Команда **Prepare Current Product** пересоздаёт сцену и ресурсы. Для обычного запуска она не нужна.

## Сборка для Android

Для сборки Android нужен локальный файл `Assets/google-services.json` из Firebase для пакета `com.asteriagroup.colorpuzzle`. Его использует [сборщик Crashlytics](Assets/_RedCub/Editor/FirebaseAndroidBuild.cs). Файл исключён из Git.

1. Выполните **Tools → RedCub → Endless → Validate Current Product**. Проверка охватывает ссылки сцены, языковые таблицы, шрифты и восстановление партий.
2. Откройте **Window → General → Test Runner**. Запустите [Edit Mode](Assets/_RedCub/Tests/EditMode) и [Play Mode](Assets/_RedCub/Tests/PlayMode) в редакторе с открытым **Game View**.
3. Убедитесь, что тест `EndlessScreensTests.ResponsiveCaptureMatrix` прошёл. Он создаёт локальный отчёт `Docs/Captures/Endless/CaptureAudit.txt`. Без него проверка перед сборкой остановит процесс.
4. Выйдите из Play Mode и выберите **Tools → RedCub → Production → Build Development APK**. Сборщик использует IL2CPP, ARM64 и Android SDK 36. APK появится в `Builds/Android/SmoothSwipe/`.

## Внутри проекта

- [Движение плиток](Assets/_RedCub/Runtime/Domain/Rules/MoveEngine.cs) и [подсчёт очков](Assets/_RedCub/Runtime/Application/Session/TurnScoring.cs) написаны на C# без зависимостей от Unity. [Подсказка](Assets/_RedCub/Runtime/Application/Session/GameSession.cs) проверяет те же правила, что и ход игрока.
- [Очередь записи](Assets/_RedCub/Runtime/Infrastructure/Persistence/RunSaveQueue.cs) сохраняет партии в фоне. [Хранилище](Assets/_RedCub/Runtime/Infrastructure/Persistence/SessionFileStore.cs) проверяет контрольную сумму и поддерживает резервную копию.
- [Интерфейс](Assets/_RedCub/Runtime/Presentation) использует uGUI, TextMesh Pro и Input System. [Рекламный адаптер](docs/AdPlacements.md) в сцене не назначен.
- [Исходные листы](Tools/Art/EndlessSources) нужны для пересоздания графики. [Манифест](Assets/_RedCub/Art/Endless/art-manifest.json) содержит координаты фрагментов.

Лицензии сторонних ресурсов — [Nunito](Assets/_RedCub/Fonts/OFL.txt), [Liberation Sans](Assets/TextMesh%20Pro/Fonts/LiberationSans%20-%20OFL.txt) и [uGUI](docs/Unity-Companion-License.md).
Перед отправкой изменений прочитайте [правила работы с Git](https://github.com/greedval-us/.github/blob/main/CONTRIBUTING.md).
