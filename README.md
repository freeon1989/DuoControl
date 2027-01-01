# DuoControl

![DuoControl](docs/hero.jpg)

Неофициальная панель управления колонками JBL Quantum Duo для Windows.

[![Release](https://img.shields.io/github/v/release/freeon1989/DuoControl)](https://github.com/freeon1989/DuoControl/releases)
[![Downloads](https://img.shields.io/github/downloads/freeon1989/DuoControl/total)](https://github.com/freeon1989/DuoControl/releases)
[![License](https://img.shields.io/github/license/freeon1989/DuoControl)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows-0078D6)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)

## Возможности

- 🔊 Громкость и отключение звука через Windows Core Audio.
- 🎚 Быстрый выбор уровня и громкость по умолчанию при запуске и после реального повторного подключения USB. Краткий сбой опроса больше не сбрасывает громкость. Автоприменение можно отключить. Журнал всех изменений громкости и mute, включая чужие, пишется в `%LOCALAPPDATA%\DuoControl\log.txt`. Удержание выбранной громкости выключено по умолчанию.
- 📌 Запуск вместе с Windows, работа в трее (`/tray`).
- ⬇ Экран прошивки: проверка сайта JBL, загрузка официального архива V46 и проверка SHA-256.
- 🌙 Тёмная рамка окна, меню трея и диалоги в том же тёмном стиле.

## Скриншоты

Снимки сняты с собранного `DuoControl.exe` на Windows, вместе с рамкой окна.

![Главное окно DuoControl](docs/main.png)

![Диалог прошивки](docs/firmware.png)

## Скачать и установить

1. Откройте [Releases](https://github.com/freeon1989/DuoControl/releases) и скачайте `DuoControl.exe` или `DuoControl.zip`.
2. Запустите `DuoControl.exe`. Установка не нужна: это один переносимый файл.
3. Нужна Windows 10 или Windows 11 с .NET Framework 4.8.

Чтобы панель открывалась при входе в Windows, включите пункт «Запускать вместе с Windows». Программа стартует в трее.

## Прошивка

Архив прошивки в репозиторий и в релизы не входит.

1. Подключите колонки по USB.
2. Откройте «Прошивка» и нажмите «Проверить», чтобы увидеть версию на сайте JBL.
3. Нажмите «Скачать V46». DuoControl берёт официальный архив с сайта JBL / Harman и принимает его только при совпадении SHA-256.
4. Нажмите «Установить V46» и подтвердите запуск официального установщика JBL.

Во время обновления не отключайте USB и питание. Если колонки работают исправно, повторно ставить V46 не нужно. Установщик JBL не подписан и запросит права администратора.

## Сборка из исходников

Нужны Windows и .NET Framework 4.8 / SDK, который умеет собирать `net48`.

```text
dotnet build DuoControl.csproj -c Release
```

Готовый файл: `bin\DuoControl.exe`.

Скриншоты интерфейса:

```text
bin\DuoControl.exe /screenshot docs
```

## FAQ

**Можно ли управлять RGB-подсветкой из программы?**  
Нет. Подсветка, цвет, Surround и автосон переключаются кнопками на самих колонках. JBL указывает, что Quantum Duo не поддерживается QuantumENGINE, и управление этими функциями по USB не подтверждено.

**Почему в окне «Нет подключения»?**  
Колонки должны быть включены и подключены по USB. Имя аудиоустройства Windows должно содержать `Quantum Duo`.

**Программа официальная?**  
Нет. DuoControl не связан с JBL, Harman или их партнёрами. Названия JBL и Quantum Duo принадлежат их владельцам.

## English

DuoControl is an unofficial Windows panel for JBL Quantum Duo speakers: volume, mute, tray startup, and a firmware screen that downloads the official V46 package from JBL and checks SHA-256. RGB lighting stays on the speakers. Not affiliated with JBL or Harman.

License: [MIT](LICENSE).
