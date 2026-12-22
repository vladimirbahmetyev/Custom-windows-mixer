; Установщик SoundControl для Windows (Inno Setup 6).
; Собирается скриптом build-windows.ps1 из корня репозитория — он готовит папку stage.

#define AppName "SoundControl"
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef Stage
  #define Stage "..\..\build\stage"
#endif

[Setup]
AppId={{8F3A6C21-5D4E-4B7A-9E12-3C6B0A7D9F45}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Vladimir Bakhmetev
AppPublisherURL=https://github.com/vladimirbahmetyev/Custom-windows-mixer
VersionInfoVersion={#AppVersion}
; метаданные установщика: SignPath сверяет имя продукта и версию при подписи
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
VersionInfoCompany=Vladimir Bakhmetev
VersionInfoCopyright=Copyright (c) 2026 Vladimir Bakhmetev, MIT License
DefaultDirName={localappdata}\Programs\SoundControl
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
; ставим только для текущего пользователя: не нужны права администратора
PrivilegesRequired=lowest
OutputDir=..\..\dist
OutputBaseFilename=SoundControl-Setup
SetupIconFile=..\..\SoundControl\app.ico
UninstallDisplayIcon={app}\SoundControl.exe
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
; программу закрываем сами (PrepareToInstall), без окна «закройте приложения»
CloseApplications=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; язык — по языку Windows (русский или английский), без окна выбора
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
ru.FinishedLabel=Готово! SoundControl запущен — его значок в трее рядом с часами (если не видно, загляни под стрелку «^»).%n%nРаз в сутки программа проверяет обновления на GitHub; больше она ничего не отправляет. Отключить: настройки → «Обновляться автоматически».
en.FinishedLabel=Done! SoundControl is running: its icon is in the tray next to the clock (if you don't see it, look under the "^" arrow).%n%nOnce a day it checks GitHub for updates and sends nothing else. To turn this off: settings → "Update automatically".

[CustomMessages]
ru.DesktopIcon=Ярлык на рабочем столе
en.DesktopIcon=Desktop shortcut
ru.Autostart=Запускать вместе с Windows (рекомендуется)
en.Autostart=Start with Windows (recommended)
ru.RunApp=Запустить {#AppName}
en.RunApp=Start {#AppName}
ru.NeedRuntime=Для работы SoundControl нужен .NET Desktop Runtime 8 (или новее), а он не найден.%n%nОткрыть страницу загрузки? Поставь «.NET Desktop Runtime x64», затем запусти SoundControl.
en.NeedRuntime=SoundControl needs .NET Desktop Runtime 8 (or newer), which was not found.%n%nOpen the download page? Install ".NET Desktop Runtime x64", then start SoundControl.

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked
Name: "autostart"; Description: "{cm:Autostart}"

[Files]
Source: "{#Stage}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{userprograms}\{#AppName}"; Filename: "{app}\SoundControl.exe"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\SoundControl.exe"; Tasks: desktopicon

[Registry]
; тот же формат, что пишет сама программа (Autostart.cs): путь в кавычках
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; \
  ValueName: "SoundControl"; ValueData: """{app}\SoundControl.exe"""; \
  Flags: uninsdeletevalue; Tasks: autostart

[Run]
; Тихое обновление из трея (/SILENT): запустить программу снова, без вопросов
Filename: "{app}\SoundControl.exe"; Flags: nowait; Check: WizardSilent
; Обычная установка
Filename: "{app}\SoundControl.exe"; Description: "{cm:RunApp}"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM SoundControl.exe"; Flags: runhidden; RunOnceId: "StopApp"

[Code]
// .NET Desktop Runtime 8+ (программа собрана с RollForward=LatestMajor)
function HasDesktopRuntime: Boolean;
var
  Rec: TFindRec;
  Dir: String;
  Major: Integer;
begin
  Result := False;
  Dir := ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App');
  if FindFirst(Dir + '\*', Rec) then
  try
    repeat
      if (Rec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0) and (Pos('.', Rec.Name) > 1) then
      begin
        Major := StrToIntDef(Copy(Rec.Name, 1, Pos('.', Rec.Name) - 1), 0);
        if Major >= 8 then Result := True;
      end;
    until Result or not FindNext(Rec);
  finally
    FindClose(Rec);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if (CurStep = ssPostInstall) and not WizardSilent and not HasDesktopRuntime then
    if MsgBox(CustomMessage('NeedRuntime'), mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/8.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

// перед установкой/обновлением — закрыть запущенную версию, иначе exe занят
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM SoundControl.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(800);
  Result := '';
end;

// автозапуск мог включить сам трей (галочка в меню) — убрать его при удалении в любом случае
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SoundControl');
end;
