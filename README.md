# DuoControl

Неофициальная панель управления колонками JBL Quantum Duo для Windows.

Unofficial Windows control panel for JBL Quantum Duo speakers.

## Возможности

- Громкость и отключение звука через Windows Core Audio.
- Быстрый выбор уровня, громкость по умолчанию при запуске и подключении USB.
- Запуск вместе с Windows в трее (`/tray`).
- Экран прошивки: проверка страницы JBL, загрузка официального архива V46 и проверка SHA-256.

Подсветка, цвет, Surround и автосон управляются кнопками на самих колонках. Управление этими функциями по USB не подтверждено.

## Скачать

Готовый файл: [Releases](https://github.com/freeon1989/DuoControl/releases).

Нужна Windows с .NET Framework 4.8. Программа — один переносимый `DuoControl.exe`.

## Прошивка

Архив прошивки в репозиторий и в релизы не входит. DuoControl скачивает его с официального сайта JBL / Harman и принимает файл только при совпадении SHA-256. Не отключайте USB и питание во время обновления.

## Сборка

```text
dotnet build DuoControl.csproj -c Release
```

Готовый файл: `bin\DuoControl.exe`.

Скриншоты интерфейса снимаются с собранного exe:

```text
bin\DuoControl.exe /screenshot docs
```

## Скриншоты

Снимки сняты с собранного `DuoControl.exe` через `DrawToBitmap`.

![Главное окно DuoControl](docs/main.png)

![Диалог прошивки](docs/firmware.png)

## Важно

DuoControl не связан с JBL, Harman или их партнёрами и не является официальным продуктом. Названия JBL и Quantum Duo принадлежат их владельцам.

Лицензия: [MIT](LICENSE).
