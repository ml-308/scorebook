; 成绩册 ScoreBook 安装脚本（Inno Setup 6）
; 编译：iscc installer\ScoreBook.iss
; 产物：installer\Output\ScoreBook-1.1.10-setup.exe

#define AppName "成绩册 ScoreBook"
#define AppShortName "ScoreBook"
#define AppVersion "1.1.10"
#define AppPublisher "ml-308"
#define AppUrl "https://github.com/ml-308/scorebook"
#define AppExe "ScoreBook.exe"
#define BuildDir "..\dist"

[Setup]
AppId={{8F3A5C21-6A4E-4C0B-9E1D-7B2E5D9A1C34}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} 安装程序
VersionInfoProductName={#AppName}
DefaultDirName={autopf}\{#AppShortName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
LicenseFile=..\LICENSE
OutputDir=Output
OutputBaseFilename=ScoreBook-{#AppVersion}-setup
SetupIconFile=..\src\ScoreBook.App\Assets\app.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "chinesesimp"; MessagesFile: "compiler:Default.isl"

[Messages]
SetupAppTitle=安装 {#AppName}
SetupWindowTitle=安装 {#AppName} {#AppVersion}
WelcomeLabel1=欢迎安装 [name]
WelcomeLabel2=即将在这台电脑上安装 [name/ver]。%n%n程序为单文件绿色应用，成绩数据保存在你自己的电脑上，安装过程不会联网。%n%n点击「下一步」继续。
WizardSelectDir=选择安装位置
SelectDirDesc=要把 [name] 安装到哪里？
SelectDirLabel3=安装程序将把 [name] 安装到下面的文件夹。
SelectDirBrowseLabel=点击「浏览」可以换个文件夹；直接点「下一步」使用默认位置。
WizardReady=准备安装
ReadyLabel1=安装程序已经准备好，即将开始安装 [name]。
ReadyLabel2a=点击「安装」开始安装；想改点什么就点「上一步」。
WizardInstalling=正在安装
InstallingLabel=正在复制文件，请稍候…
FinishedHeadingLabel=[name] 安装完成
FinishedLabel=点击「完成」退出安装程序。桌面快捷方式可以直接启动 [name]。
FinishedLabelNoIcons=[name] 已安装到你的电脑上。
ClickFinish=点击「完成」退出安装程序。
WizardSelectTasks=选择附加任务
SelectTasksDesc=还想做哪些事？
SelectTasksLabel2=请选择安装 [name] 时要执行的附加任务，然后点击「下一步」。
WizardSelectProgramGroup=选择开始菜单文件夹
SelectStartMenuFolderDesc=要把程序的快捷方式放在哪里？
SelectStartMenuFolderLabel3=安装程序将在下面的开始菜单文件夹中创建快捷方式。
WizardUninstalling=正在卸载
UninstalledAll=已从你的电脑上移除 [name]。
UninstalledMost=[name] 已卸载。%n%n个别的文件需要你手动删除。
UninstallAppFullTitle=卸载 [name]
ConfirmUninstall=确定要卸载 [name] 吗？%n%n你的成绩数据文件不会被删除，仍保留在原位置。
UninstallStatusLabel=正在移除 [name]，请稍候…
ButtonNext=下一步(&N) >
ButtonBack=< 上一步(&B)
ButtonInstall=安装(&I)
ButtonFinish=完成(&F)
ButtonCancel=取消
ButtonBrowse=浏览(&R)…
ButtonYes=是(&Y)
ButtonNo=否(&N)
ButtonOK=确定
ExitSetupTitle=退出安装
ExitSetupMessage=安装尚未完成，确定要退出吗？
CannotContinue=安装无法继续，请点击「取消」退出。
SetupAppRunningError=安装程序检测到 [name] 正在运行。%n%n请先关闭它，然后点击「确定」继续，或点击「取消」退出。
UninstallAppRunningError=卸载程序检测到 [name] 正在运行。%n%n请先关闭它，然后点击「确定」继续，或点击「取消」退出。
StatusExtractFiles=正在解压文件…
StatusCreateIcons=正在创建快捷方式…
StatusCreateRegistryEntries=正在写入注册表…
StatusRollback=正在回滚更改…

[CustomMessages]
LaunchApp=启动 {#AppName}
CreateDesktopIcon=创建桌面快捷方式
CreateQuickLaunchIcon=创建快捷启动图标

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#BuildDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion isreadme
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\sample.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\screenshots\page-dashboard.png"; DestDir: "{app}\docs"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\docs\screenshots\page-records.png"; DestDir: "{app}\docs"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\docs\screenshots\page-editpanel.png"; DestDir: "{app}\docs"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\docs"