# SoundControl

Свой микшер громкости для Windows в трее, в духе EarTrumpet.

- Клик по значку в трее открывает микшер: громкость и mute каждого выбранного устройства вывода и приложений на нём.
- По умолчанию показываются только приложения, у которых громкость **изменена** (не 100% или выключен звук). Кнопкой внизу можно показать все.
- Настройки (шестерёнка) прямо в том же окне: какие устройства показывать, автозапуск с Windows, автообновление.
- Колёсико мыши над ползунком меняет громкость на ±2%.
- Обновляется сам: раз в сутки проверяет `releases/latest.json` и тихо ставит новую версию.

## Скачать

| Windows 10/11 x64 | Версия |
|---|---|
| [SoundControl-Setup.exe](https://github.com/vladimirbahmetyev/Custom-windows-mixer/raw/main/releases/SoundControl-Setup.exe) | <!--win-->ещё не собрано<!--/win--> |

Нужен [.NET Desktop Runtime 8](https://dotnet.microsoft.com/download/dotnet/8.0) или новее. Если его нет, установщик предложит скачать.
Ставится для текущего пользователя, права администратора не нужны.

## Сборка

```powershell
winget install Microsoft.DotNet.SDK.8 JRSoftware.InnoSetup
dotnet build SoundControl -c Release      # просто собрать и запустить SoundControl\bin\Release\...\SoundControl.exe
.\build-windows.ps1                       # установщик → dist\SoundControl-Setup.exe
```

## Релиз

1. Поднять `<Version>` в [SoundControl/SoundControl.csproj](SoundControl/SoundControl.csproj).
2. Запушить в `main`.

GitHub Actions ([release.yml](.github/workflows/release.yml)) соберёт установщик, положит его в `releases/`, обновит `releases/latest.json` и версию в этом README. Установленные программы подхватят обновление в течение суток (или сразу — «Проверить обновления» в меню значка).

## Благодарности

Иконка — «Sound 2» из [Software Mansion Curved Line Icons](https://www.svgrepo.com/svg/506325/sound-2), лицензия [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Нарисована заново кодом ([installer/make-icon.ps1](installer/make-icon.ps1), [IconHelper.cs](SoundControl/IconHelper.cs)), на `.ico` добавлен цветной фон.

Работа со звуком — [NAudio](https://github.com/naudio/NAudio) (MIT).
