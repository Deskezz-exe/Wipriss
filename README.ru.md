<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/logo/wipriss.svg">
    <img src="assets/logo/wipriss-dark.svg" alt="Wipriss" width="96">
  </picture>
</p>

<h1 align="center">Wipriss</h1>

<p align="center">
  <b>Островок вверху экрана Windows.<br>Десяток маленьких утилит в одном месте.</b>
</p>

<p align="center">
  <a href="https://github.com/Deskezz-exe/Wipriss/releases/latest"><img src="https://img.shields.io/github/v/release/Deskezz-exe/Wipriss?style=flat-square&label=%D0%B2%D0%B5%D1%80%D1%81%D0%B8%D1%8F&color=2f2f35" alt="Версия"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-2f2f35?style=flat-square" alt="Windows 10 и 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/%D0%BB%D0%B8%D1%86%D0%B5%D0%BD%D0%B7%D0%B8%D1%8F-MIT-2f2f35?style=flat-square" alt="MIT"></a>
  <a href="https://github.com/Deskezz-exe/Wipriss/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/Deskezz-exe/Wipriss/ci.yml?style=flat-square&label=%D1%82%D0%B5%D1%81%D1%82%D1%8B" alt="Тесты"></a>
</p>

<h3 align="center">
  <a href="https://github.com/Deskezz-exe/Wipriss/releases/latest">⬇️ Скачать</a>
  &nbsp;·&nbsp;
  <a href="README.md">🇬🇧 In English</a>
</h3>

<p align="center">
  <img src="assets/readme/home.png" alt="Раскрытый островок Wipriss: задачи, часы, таймер, Claude Code и Codex" width="860">
</p>

Пока вы не наведёте мышь, это просто маленькая пилюля.

<p align="center">
  <img src="assets/readme/pill.png" alt="Закрытый островок" width="620">
</p>

## Что умеет

| | |
|---|---|
| 📸&nbsp;**Скриншоты** | Область, весь экран или страница целиком со скроллом. Редактор внутри. <kbd>PrtSc</kbd> |
| 📊&nbsp;**Таблицы** | Открыть, найти, поправить и сохранить XLSX и CSV без Excel. Читает и XLS, XLSB, ODS. |
| 🎙️&nbsp;**Голосовой&nbsp;ввод** | Говорите, и текст печатается у курсора. Работает без интернета. |
| 📋&nbsp;**Буфер&nbsp;обмена** | Последние 20 копий, нужные можно закрепить. Секреты из менеджеров паролей пропускает. |
| 📝&nbsp;**Заметки** | Записать мысль, не отрываясь от дела. <kbd>Win</kbd>+<kbd>Alt</kbd>+<kbd>N</kbd> |
| ✅&nbsp;**Задачи&nbsp;и&nbsp;таймер** | Всегда под рукой на главном экране. |
| 🖼️&nbsp;**Конвертер&nbsp;картинок** | Формат, размер, вес файла, удаление фона. |
| 🎵&nbsp;**Музыка** | Что играет в любой программе и кнопки управления. |
| 🤖&nbsp;**ИИ-агенты** | Чем заняты Claude Code и Codex и когда они ждут вас. |
| 🔌&nbsp;**Порты** | Какая программа заняла порт, кто её запустил, и кнопка «Остановить». |
| 🧹&nbsp;**Очистка** | Мусор, программы и их остатки. Удаляет только то, что вы подтвердили. |
| 🔋&nbsp;**Нагрузка&nbsp;и&nbsp;заряд** | Процессор, видеокарта, память, сеть, заряд мышей и наушников. |

У каждого модуля свой переключатель. Что выключено, то не загружается.

<p align="center">
  <img src="assets/readme/table.png" alt="Таблица в Wipriss" width="860">
</p>

## Установка

1. Скачайте `Wipriss-Setup` со страницы [последнего релиза](https://github.com/Deskezz-exe/Wipriss/releases/latest).
2. Запустите. Права администратора не нужны, доустанавливать ничего не надо.
3. Наведите мышь на островок вверху экрана.

<details>
<summary><b>Windows пишет «Система Windows защитила ваш компьютер». Что делать?</b></summary>
<br>

Установщик пока не подписан, а новые файлы Windows не знает. Нажмите **Подробнее**, затем **Выполнить в любом случае**.

Файл можно проверить самому: каждый релиз собирает GitHub Actions из этого кода, к нему приложены SHA-256 и подтверждение сборки.

```powershell
gh attestation verify Wipriss-Setup-0.1.0.exe --repo Deskezz-exe/Wipriss
```

</details>

<details>
<summary><b>Установка одной командой</b></summary>
<br>

Скачивает тот же установщик, сверяет SHA-256 и открывает его. Обычно без предупреждения.

```powershell
irm https://raw.githubusercontent.com/Deskezz-exe/Wipriss/main/install.ps1 | iex
```

</details>

<details>
<summary><b>Обновления, данные, удаление</b></summary>
<br>

- **Обновления.** Раз в день Wipriss спрашивает у GitHub, нет ли новой версии (можно выключить), и ставит её только с вашего согласия.
- **Данные.** Всё лежит в `%USERPROFILE%\Wipriss`. Заметки, буфер и задачи зашифрованы под вашу учётную запись Windows.
- **Удаление.** Параметры Windows → Приложения. Wipriss убирает за собой и спрашивает про заметки, сохранённые скриншоты остаются.
- **Из ярлыка.** `Wipriss.exe --open clipboard` (или `ports`, `cleaner`) сразу открывает модуль.

</details>

## Лёгкий и приватный

- **Лёгкий.** Около 26 МБ в диспетчере задач и 0,1% процессора в покое, замер на моём ПК. Тяжёлая работа идёт в отдельных процессах, которые потом закрываются.
- **Без рекламы, регистрации и слежки.** В интернет Wipriss ходит только проверить обновления и скачать то, о чём вы попросили.
- **Голос остаётся у вас.** Речь распознаётся на компьютере, микрофон включён только во время записи.
- **Открытый код.** Как он вас защищает: [SECURITY.md](SECURITY.md).

## Прочитайте, прежде чем пользоваться

> [!WARNING]
> **Я сделал Wipriss для себя, с помощью ИИ (Claude Code), и делюсь им как есть.**
>
> - Я ничего не гарантирую и ни за что не несу ответственности: за потерянные данные, удалённые файлы, сбитые настройки, сломанные программы и любой другой ущерб.
> - **Вы используете его на свой страх и риск.**
> - Осторожнее с очисткой, удалением программ и остановкой процессов: читайте список, прежде чем подтвердить.
> - Держите копии того, что вам важно.
>
> Код открыт, можно сначала заглянуть внутрь. Юридический текст в [лицензии MIT](LICENSE).

## Спасибо

Без чужой работы Wipriss бы не было. Полный список с текстами лицензий: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

**У кого взят код**

| Откуда | Автор | Что используется |
|---|---|---|
| [Filee](https://github.com/KnifeLemon/Filee) | Myeonggu Kim (KnifeLemon), MIT | Удаление однотонного фона, меню Проводника Windows 11 и скрипт его сборки |
| [HaloBattery](https://github.com/HeyOkay/HaloBattery) | авторы HaloBattery, MIT | Как мыши, клавиатуры и гарнитуры сообщают заряд, переписано на C# |
| [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) | Microsoft, MIT | Линейные иконки пилюли |

**Кто вдохновил идеей**

| Откуда | Автор | Идея |
|---|---|---|
| [nabyscape](https://github.com/BillyNabil/nabyscape) | BillyNabil, MIT | Сам островок: dynamic island для Windows |
| [Filee](https://github.com/KnifeLemon/Filee) | Myeonggu Kim (KnifeLemon), MIT | Бросил файлы и получил их в другом формате |
| [SuperDictate](https://github.com/shlgd/SuperDictate) | shlgd, MIT | Голосовой ввод, который работает на своём компьютере |
| [OpenScreen](https://github.com/getopenscreen/openscreen) | участники OpenScreen, MIT | Запись экрана (в планах) |
| [ShareX](https://github.com/ShareX/ShareX), [BleachBit](https://github.com/bleachbit/bleachbit) | их участники, GPL | Скриншоты и очистка. Только идеи, без кода |

**Библиотеки и модели**

| | Автор |
|---|---|
| [.NET и WPF](https://github.com/dotnet/wpf) | Microsoft, .NET Foundation |
| [Magick.NET](https://github.com/dlemstra/Magick.NET) и [ImageMagick](https://imagemagick.org) | Dirk Lemstra, ImageMagick Studio |
| [ExcelDataReader](https://github.com/ExcelDataReader/ExcelDataReader), [ExcelNumberFormat](https://github.com/andersnm/ExcelNumberFormat) | участники ExcelDataReader, andersnm |
| [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx), [ONNX Runtime](https://onnxruntime.ai) | k2-fsa, Microsoft |
| [GigaAM](https://github.com/salute-developers/GigaAM), [Moonshine](https://github.com/moonshine-ai/moonshine), [Whisper](https://github.com/openai/whisper) | Salute Developers, Useful Sensors, OpenAI |
| [Inno Setup](https://jrsoftware.org/isinfo.php), [Zig](https://ziglang.org) | Jordan Russell и Martijn Laan, участники Zig |

Забыл про вас? Напишите, добавлю.

## Для связи

[Telegram](https://t.me/dessguides) · [Instagram](https://www.instagram.com/deskezz.exe) · [Сообщить о проблеме](https://github.com/Deskezz-exe/Wipriss/issues)

<p align="center"><sub><a href="LICENSE">MIT</a> © 2026 Deskezz-exe</sub></p>
