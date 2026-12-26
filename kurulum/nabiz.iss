; Nabız kurulum programı. scripts\paketle.ps1 ile üretilir: ISCC /DSurum=1.0.0 kurulum\nabiz.iss
#ifndef Surum
  #error Surum verilmedi; scripts\paketle.ps1 kullan
#endif

[Setup]
AppId={{6E0B5C52-7A3F-4E0B-9C1D-2F5A8D41B7E6}
AppName=Nabız
AppVersion={#Surum}
AppVerName=Nabız {#Surum}
AppPublisher=Semih Eren
AppPublisherURL=https://github.com/Semiheren05/nabiz
AppSupportURL=https://github.com/Semiheren05/nabiz/issues
AppUpdatesURL=https://github.com/Semiheren05/nabiz/releases/latest
VersionInfoVersion={#Surum}
VersionInfoDescription=Nabız kurulumu
SourceDir=..
OutputDir=cikti
OutputBaseFilename=NabizKurulum-{#Surum}
SetupIconFile=src\Nabiz.App\nabiz.ico
UninstallDisplayIcon={app}\Nabiz.App.exe
UninstallDisplayName=Nabız
InfoBeforeFile=kurulum\once-oku.txt
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19045
; Yönetici modunun güvenliği için yer sabittir: burayı yalnızca yöneticiler değiştirebilir.
DefaultDirName={commonpf64}\Nabiz
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
; Pencere kapatılınca Nabız gizlenir; onu aşağıda --kapat ile kapatıyoruz.
CloseApplications=no
SetupMutex=NabizKurulum

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol ekle"; Flags: unchecked

[InstallDelete]
Type: filesandordirs; Name: "{app}\tools"
Type: filesandordirs; Name: "{app}\lisanslar"

[Files]
Source: "cikti\paket\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{commonprograms}\Nabız"; Filename: "{app}\Nabiz.App.exe"
Name: "{commondesktop}\Nabız"; Filename: "{app}\Nabiz.App.exe"; Tasks: masaustu

[Run]
Filename: "{app}\Nabiz.App.exe"; Description: "Nabız'ı aç"; Flags: postinstall nowait runasoriginaluser skipifsilent

[Code]
var
  VerileriSil, IzniGeriAl: Boolean;

function Calistir(Secenek: String): Integer;
begin
  if not Exec(ExpandConstant('{app}\Nabiz.App.exe'), Secenek, '', SW_HIDE, ewWaitUntilTerminated, Result) then
    Result := -1;
end;

{ Kapatılamadıysa nedenini, sorun yoksa boş metin döndürür. Program bozuksa ya da başlamıyorsa engel sayılmaz. }
function Kapat(): String;
begin
  Result := '';
  if not FileExists(ExpandConstant('{app}\Nabiz.App.exe')) then Exit;
  case Calistir('--kapat') of
    1: Result := 'Açık olan Nabız kapatılamadı. Saatin yanındaki simgesine sağ tıklayıp Çıkış de, sonra yeniden dene.';
    3: Result := 'Nabız bu bilgisayarda başka bir kullanıcının oturumunda açık. O oturumdan çıkış yapılsın, sonra yeniden dene.';
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := Kapat();
end;
function Sor(Soru: String): Boolean;
begin
  Result := MsgBox(Soru, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;

function InitializeUninstall(): Boolean;
var
  Engel: String;
begin
  Result := True;
  Engel := Kapat();
  while Engel <> '' do
  begin
    if UninstallSilent() or (MsgBox(Engel, mbError, MB_RETRYCANCEL) <> IDRETRY) then
    begin
      Result := False;
      Exit;
    end;
    Engel := Kapat();
  end;
  if UninstallSilent() then Exit;
  VerileriSil := Sor('Ayarların ve oyun raporların da kalıcı olarak silinsin mi?' + #13#10#13#10 + 'Hayır dersen Nabız''ı yeniden kurduğunda kaldığın yerden devam edersin.');
  if Calistir('--kaldir sor') = 10 then
    IzniGeriAl := Sor('FPS izni de geri alınsın mı?' + #13#10#13#10 + 'Hesabın "Performans Günlüğü Kullanıcıları" grubundan çıkarılır. Bu izni başka bir program da kullanıyorsa Hayır de.');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Secenek: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  Secenek := '--kaldir';
  if VerileriSil then Secenek := Secenek + ' veriler';
  if IzniGeriAl then Secenek := Secenek + ' izin';
  if (Calistir(Secenek) <> 0) and not UninstallSilent() then
    MsgBox('Nabız kaldırılıyor, ama bazı kayıtlar temizlenemedi. Nabız açıksa kapatıp bilgisayarı yeniden başlatman yeterli olabilir.', mbInformation, MB_OK);
end;
