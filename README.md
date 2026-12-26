# SImulator Autohost

SImulator Autohost позволяет провести партию в «Свою игру» за одним компьютером или с телефонами в локальной сети. Программа открывает пак `.siq`, выводит табло и ведёт игру без ведущего. Локальная модель Qwen помогает оценивать ответы на компьютере организатора. Проект основан на [SImulator Владимира Хиля](https://github.com/VladimirKhil/SI).

Единый публичный репозиторий проекта — [Jewilor/SImulator-Autohost](https://github.com/Jewilor/SImulator-Autohost). Для новых изменений используется ветка `dev`, для стабильных версий — `master`.

## Стабильная версия 3.5.2

В **Кнопки → Веб-доступ** до старта партии можно задать два интервала оспаривания (от 1 до 300 секунд). По умолчанию игроку даётся **9 секунд на нажатие** после показа эталона и **20 секунд на ввод номеров** с момента нажатия. Если игрок открыл форму на последней секунде, он получает весь второй интервал. Автопереход дождётся подтверждения или окончания времени.

Там же можно включить **Требовать пароль** и ввести свой пароль (до 256 символов, регистр и пробелы учитываются). Пустое поле при включённой защите создаёт случайный код партии. Снимите флажок для входа без пароля. Собственный пароль действует в текущем сеансе SImulator и не записывается в настройки на диск.

На устройстве подключённого игрока кнопка **Пауза** останавливает игру и отсчёт оспаривания. Любой подключённый игрок может нажать **Продолжить игру**. Состояние синхронизируется с компьютером организатора.

## Версия 3.5.1

- **Исправлено.** В вопросах «Трек + исполнитель» и «Трек + группа» программа засчитывает обе части в любом порядке, с тире или без него. Например, `Eminem - Venom`, `Venom - Eminem`, `Venom Eminem` и `Eminem Venom` дают полный балл.
- **Изменено.** SImulator сверяет название и исполнителя по ключу пака до обращения к Qwen. Та же проверка действует при оспаривании. Если в ключе указаны обе части, одного названия или исполнителя недостаточно, кроме случаев, когда автор указал такой ответ отдельно.
- **Проверка по смыслу.** Qwen сравнивает ответ с ключом, комментариями и правилами автора. Она использует знания из обучения для распознавания синонимов, переводов, транслитераций и перефразировок. Для спорных музыкальных ответов добавлен отдельный промпт. Распространённые варианты записи кириллицей и латиницей сравниваются напрямую.
- **Оспаривание.** До показа эталона ответ перепроверяет Qwen. После показа выбранные ответы засчитываются автоматически. На табло появляется имя участника, который первым нажал кнопку.

## Что добавлено в форке

- Игра без ведущего сама запускает таймер, начисляет очки за верный ответ, применяет штрафы по настройкам и возвращает игроков к таблице после показа эталона.
- Первый игрок выбирает первый вопрос. Затем таблица появляется на телефоне игрока с правом выбора. Если никто не дал верного ответа, право выбора сохраняется.
- Qwen может засчитать перефразировку или известное другое название. Правила пака позволяют начислить половину баллов, например за название мультфильма вместо имени персонажа. Оспаривание доступно через веб-кнопки.
- В заданиях на поиск объекта игрок увеличивает изображение и подтверждает точку. Если автор пака указал координаты, программа использует их. При отсутствии координат она может предложить область с помощью Qwen и проверить её по фрагменту. Если область не подтверждается, вопрос пропускается без изменения счёта.
- По умолчанию веб-доступ защищён кодом партии. Сборка Windows не отправляет статистику запусков и отчёты о сбоях на сервер SIGame.

## Установка и запуск

1. Скачайте [офлайн-сборку Windows x64](https://github.com/Jewilor/SImulator-Autohost/releases/latest) и распакуйте её в отдельную папку. Стабильные версии собираются из master, предварительные — из dev.
2. Запустите `SImulator.exe`. Если встроенное табло требует WebView2, запустите приложенный `OfflinePrerequisites\MicrosoftEdgeWebView2RuntimeInstallerX64.exe`.
3. На вкладке **Старт** выберите собственный или разрешённый к использованию пак `.siq`. Укажите число игроков и способ вывода табло. Для одного монитора можно выбрать режим **Окно**.
4. Включите **Играть без ведущего** и, если нужна проверка по смыслу, **Проверять ответы локальной моделью**. Штрафы настраиваются в **Правилах игры**.
5. Если игроки используют телефоны, выберите **Кнопки → Веб-доступ** до старта. После начала партии откройте на телефонах адрес из окна SImulator. В сборке с защитой входа введите PIN и выберите имя игрока. Телефоны и компьютер должны быть в одной доверенной локальной сети.

### Как оспорить ответы

1. **До показа эталона** кнопку **Оспорить** видит только текущий отвечающий. Укажите номера игроков и нажмите **Подтвердить**. Если ответ ещё не отправлен, программа дождётся его. Qwen перепроверит указанные ответы. При повторном отказе счёт сохраняется.
2. **После показа эталона** в течение настроенного интервала (по умолчанию 9 секунд) кнопку видят только участники, которые отправили ответ. Первый нажавший выбирает, кому засчитать ответ. SImulator сразу начисляет полную стоимость без обращения к Qwen. При открытой форме эталон остаётся на экране до завершения выбора или таймера.

На каждом этапе доступ к форме получает только один участник. Номера соответствуют местам на табло. Введите `1` для первого игрока, `2,3` для второго и третьего или `1-5` для первых пяти. Программа учитывает только полученные ответы и каждую оценку пересчитывает один раз. Если игрок потерял 200 очков, а ответ засчитан, его счёт увеличится на 400 очков.

Подробности обработки данных приведены в [политике конфиденциальности](PRIVACY.md).

## Подключение Qwen

Рекомендуемая модель — **Qwen3‑VL‑2B‑Instruct Q4_K_M** с проектором **Q8_0** из того же [официального репозитория Qwen](https://huggingface.co/Qwen/Qwen3-VL-2B-Instruct-GGUF). В полной офлайн-сборке файлы уже лежат в `answer-model`, рядом с приложением.

| Файл в `answer-model` | Назначение |
| --- | --- |
| `llama-server.exe` и DLL из его Windows x64 CPU-сборки | Локальный движок [llama.cpp](https://github.com/ggml-org/llama.cpp/releases) |
| `qwen.gguf` | `Qwen3VL-2B-Instruct-Q4_K_M.gguf` |
| `mmproj.gguf` | `mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf` для работы с изображениями |
| `prompts.json` | Пять системных промптов |

SImulator сам запускает движок на `127.0.0.1` при старте игры с включённой локальной проверкой. Аккаунт Qwen и внешний API не требуются. Модель и проектор берите из одной версии комплекта.

В `prompts.json` поля `gradeAnswer` и `gradeNamedAnswer` задают правила оценки текста и частичного зачёта. Поле `gradeTrackAnswer` отвечает за смысловую проверку музыкальных пар. Поле `locateImage` задаёт поиск области, а `confirmRegion` — проверку фрагмента. После изменения файла начните новую партию. Сохраните все пять полей и указанные в них имена полей ответа. При ошибке JSON или пустом промпте программа покажет ошибку запуска локальной проверки.

### Рекомендуемое железо

Для партии с Qwen разумно начать с Windows 10/11 x64, процессора с AVX2, 16 ГБ оперативной памяти и 5 ГБ свободного места для архива и распаковки. Это ориентир для комфортной работы, а не проверенные минимальные требования. Текущая конфигурация использует CPU. Дискретная видеокарта не нужна. Скорость зависит от процессора, длины текста и размера картинки. Проверьте несколько вопросов на компьютере организатора до игры.

## Сборка из исходников

Публичная копия собирается без унаследованных ключей сборок .NET.

На Windows установите .NET 10 SDK и клонируйте репозиторий через Git. Тестовые паки доступны в клоне и исключены из ZIP с исходным кодом. При первом восстановлении зависимостей нужен доступ к NuGet. В корне репозитория выполните следующие команды.

```powershell
dotnet publish src/SImulator/SImulator/SImulator.csproj -c Release -r win-x64 --self-contained true -o out/SImulator
dotnet test test/SImulator/SImulator.ViewModel.Tests/SImulator.ViewModel.Tests.csproj -c Debug
```

Сборка находится в `out/SImulator`. В ней уже есть `answer-model/prompts.json`. Для самостоятельной комплектации добавьте в эту папку движок, модель и проектор из раздела «Подключение Qwen». Для передачи на ПК без интернета приложите [автономный установщик WebView2 x64](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution#offline-deployment) и [лицензионные уведомления компонентов](THIRD-PARTY-NOTICES.md). Пользовательские паки и настройки организатора в дистрибутив не включаются.

GitHub Actions в ветках `dev` и `master` запускает тесты, выполняет сборку Windows x64 и проверяет наличие конфигурации Qwen и отсутствие `.siq` в папке публикации. [Workflow](.github/workflows/simulator-dev.yml)

## Лицензия и использование паков

Код SIGame и SImulator из репозитория SI распространяется по [MIT](LICENSE). Qwen3‑VL‑2B‑Instruct GGUF имеет лицензию Apache 2.0. Веб-компоненты SIOnline имеют собственную лицензию GPL‑3.0. [Источники и уведомления](THIRD-PARTY-NOTICES.md)

Это независимая модификация проекта Владимира Хиля. Модель может ошибаться на неоднозначных ответах и сложных изображениях. Для надёжной проверки поиска задавайте точку и допуск непосредственно в паке через SIQuester.

Используйте паки, которые вы создали сами или имеете право использовать. Публикуйте вопросы, изображения, музыку и видео только на условиях их авторов и правообладателей. Лицензия программы не определяет права на содержимое пака. Храните свои `.siq` отдельно от исходников и не прикладывайте их к публичным отчётам об ошибках без разрешения правообладателей. Для воспроизведения ошибки используйте небольшой искусственный пример.

## Другие проекты SI

Desktop applications and shared libraries for the SI family of projects:

- **SIGame** — desktop game client and host UI
- **SIQuester** — package editor
- **SImulator** — offline presentation/simulator app
- **SICore** — game/session orchestration, messaging, and runtime logic
- **Common** — reusable engines, package APIs, UI libraries, and helpers

## Requirements

- **.NET 10 SDK** is required to compile the main solutions.
- **Visual Studio 2026** is required to publish the SImulator ClickOnce application.
- **WiX Toolset** is required to build app installers.

## Start here

- [`ARCHITECTURE.md`](ARCHITECTURE.md) — repository-wide map, entry points, and common workflows
- [`NAVIGABILITY_REPORT.md`](NAVIGABILITY_REPORT.md) — assessment of code structure and documentation gaps

## Area guides

- [`src/SICore/SICore/README.md`](src/SICore/SICore/README.md) — core game/session runtime guide
- [`src/SIGame/README.md`](src/SIGame/README.md) — SIGame app and view model guide
- [`src/SIQuester/README.md`](src/SIQuester/README.md) — SIQuester editor guide
- [`src/SImulator/README.md`](src/SImulator/README.md) — SImulator guide
- [`src/Common/SIEngine/DOCUMENTATION.md`](src/Common/SIEngine/DOCUMENTATION.md) — package-level engine behavior
- [`src/Common/SIEngine.Core/DOCUMENTATION.md`](src/Common/SIEngine.Core/DOCUMENTATION.md) — question-level engine behavior
- [`src/SICore/SICore/GAME_AGENT_DOCUMENTATION.md`](src/SICore/SICore/GAME_AGENT_DOCUMENTATION.md) — game agent messaging protocol
- [`src/Common/SIPackages/README.md`](src/Common/SIPackages/README.md) — SIQ package format and APIs

## Repository layout

- `src/Common` — shared libraries used by multiple apps
- `src/SICore` — game/session runtime and network infrastructure
- `src/SIGame` — main desktop game application
- `src/SIQuester` — package editing tools
- `src/SImulator` — simulator/presentation app
- `test` — tests, generally grouped by product area
- `assets` — schemas and supporting assets
- `tools`, `deploy`, `web` — supporting infrastructure and packaging

## Solutions

- **SImulator** — SIGame offline app for hosting a game with a single computer and projector
- **SIQuester** — SIGame questions editor
- **SIGame** — SIGame desktop app

## Key projects

- `src/Common/Notions` — helper methods for working with strings
- `src/Common/SI.GameServer.Client` — client for the SIGame server
- `src/Common/SI.GameServer.Contract` — SIGame server contract
- `src/Common/SIEngine` — package-level SIGame engine
- `src/Common/SIEngine.Core` — question-level engine
- `src/Common/SIPackages` — SIQ package model and persistence APIs
- `src/Common/SIUI` — shared SIGame table UI
- `src/Common/Utils` — auxiliary shared classes
- `src/SIQuester/QTxtConverter` — text-to-package conversion
- `src/SICore/SICore` — high-level SIGame runtime
- `src/SICore/SICore.Connections` — low-level network connection abstractions
- `src/SICore/SICore.Network` — network nodes and client abstractions
- `src/SICore/SIData` — shared models for client and server

## Practical navigation tips

### If you need to change gameplay runtime behavior
Start with:

- `src/SICore/SICore/README.md`
- `src/SICore/SICore/GameRunner.cs`
- `src/SICore/SICore/Clients/Game/GameController.cs`
- `src/SICore/SICore/Clients/Game/Game.cs`

### If you need to change question or package engine behavior
Start with:

- `src/Common/SIEngine/DOCUMENTATION.md`
- `src/Common/SIEngine.Core/DOCUMENTATION.md`
- `src/Common/SIEngine/GameEngine.cs`
- `src/Common/SIEngine.Core/QuestionEngine.cs`

### If you need to change SIGame desktop UI behavior
Start with:

- `src/SIGame/README.md`
- `src/SIGame/SIGame/App.xaml.cs`
- `src/SIGame/SIGame.ViewModel/ViewModel/MainViewModel.cs`

### If you need to change package editing behavior
Start with:

- `src/SIQuester/README.md`
- `src/SIQuester/SIQuester/App.xaml.cs`
- `src/SIQuester/SIQuester.ViewModel/Workspaces/MainViewModel.cs`
- `src/SIQuester/SIQuester.ViewModel/Workspaces/QDocument.cs`

### If you need to change simulator behavior
Start with:

- `src/SImulator/README.md`
- `src/SImulator/SImulator/App.xaml.cs`
- `src/SImulator/SImulator.ViewModel/ViewModel/MainViewModel.cs`
- `src/SImulator/SImulator.ViewModel/ViewModel/GameViewModel.cs`

## Files to usually ignore during feature work

Unless the task is specifically about build output, localization generation, or resource generation, contributors can usually ignore:

- `bin/`
- `obj/`
- `Properties/Resources.Designer.cs`
- generated `*.g.cs` and `*.g.i.cs` files
- very large static resource dictionaries unless the task is about theme/resource definitions

## Build

- `dotnet build src\SIGame\SIGame\SIGame.csproj`
- `dotnet build src\SIQuester\SIQuester\SIQuester.csproj`
- `dotnet build src\SImulator\SImulator\SImulator.csproj`

## Scripts

- `tools/sigame-build.ps1` — builds a SIGame project in Release configuration and sets the provided version number
- `tools/sigame-build-msi.ps1` — builds a SIGame MSI for the provided platform
- `tools/sigame-build-setup.ps1` — builds a SIGame installer
- `tools/sigame-publish.ps1` — publishes SIGame and sets the provided version number
- `tools/siquester-build.ps1` — builds SIQuester in Release configuration
- `tools/siquester-build-msi.ps1` — builds a SIQuester MSI for win-x86 and win-x64
- `tools/siquester-publish.ps1` — publishes SIQuester
- `tools/simulator-build.ps1` — builds SImulator in Release configuration
- `tools/simulator-publish.ps1` — publishes SImulator in Release configuration for win-x86 as a compressed single file
