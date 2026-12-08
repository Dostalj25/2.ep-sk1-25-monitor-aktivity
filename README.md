# Monitor aktivity

Desktopová aplikace pro sledování systému (podobná Monitoru aktivity v macOS nebo Správci úloh ve Windows).
Zobrazuje **skutečná data ze systému**: CPU, paměť, disky, síť, baterii a běžící procesy.

- C# / .NET 8, Avalonia UI 11, FluentAvaloniaUI (vzhled Windows 11), LiveCharts2, CommunityToolkit.Mvvm (MVVM)
- Běží na Windows 10/11 (x64) a macOS (Apple Silicon i Intel)

## Instalace .NET 8 SDK

| Systém | Postup |
|---|---|
| Windows | `winget install Microsoft.DotNet.SDK.8`, nebo instalátor z <https://dotnet.microsoft.com/download/dotnet/8.0> |
| macOS | Instalátor `.pkg` z <https://dotnet.microsoft.com/download/dotnet/8.0> (pro Apple Silicon zvolte Arm64), nebo `brew install --cask dotnet-sdk`. Novější SDK projekt pro .NET 8 také sestaví |

Ověření instalace: `dotnet --list-sdks` (musí obsahovat verzi 8.x nebo novější).

## Spuštění

```bash
cd monitor_aktivity
dotnet run --project ActivityMonitor.csproj
```

Při prvním spuštění se stáhnou balíčky NuGet. Projekt má nastavené `RollForward=Major`, takže poběží i tam, kde je nainstalovaný jen novější runtime (.NET 9/10).

## Hotové balíčky k rozeslání (`./build.sh`)

Na Macu spusťte `./build.sh`. Do složky `build/` vytvoří `windows/MonitorAktivity.exe` (jeden soubor),
`mac/Monitor aktivity (Apple Silicon|Intel).app`, zipy k poslání a `NAVOD.txt` pro příjemce.
Příjemce nepotřebuje .NET. Aplikace nejsou podepsané certifikátem, takže SmartScreen a Gatekeeper při prvním spuštění zobrazí varování (postup je v `NAVOD.txt`).

## Build pro distribuci (`dotnet publish`)

Příkazy vytvoří samostatnou aplikaci (self-contained), kterou lze spustit bez nainstalovaného .NET:

```bash
# Windows x64
dotnet publish ActivityMonitor.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64

# macOS Apple Silicon (M1/M2/M3/M4…)
dotnet publish ActivityMonitor.csproj -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64

# macOS Intel
dotnet publish ActivityMonitor.csproj -c Release -r osx-x64 --self-contained true -o publish/osx-x64
```

Spustitelný soubor je `publish/<rid>/ActivityMonitor` (na Windows `ActivityMonitor.exe`).
Volitelně přidejte `-p:PublishSingleFile=true` a dostanete jediný spustitelný soubor.

Pozn.: Build je nutné spouštět nad souborem `.csproj`, ne nad `.sln` (pro řešení s parametrem `-r` hlásí .NET SDK chybu NETSDK1134).

**macOS:** aplikace není podepsaná. Pokud ji Gatekeeper zablokuje, spusťte jednou
`xattr -dr com.apple.quarantine publish/osx-arm64` nebo ji otevřete přes pravé tlačítko → Otevřít.

## Struktura projektu

```
ActivityMonitor.sln / ActivityMonitor.csproj
App.axaml(.cs), Program.cs        – start aplikace, motiv, globální ošetření výjimek
Models/                           – datové záznamy (snímek systému, procesy, disky, adaptéry, nastavení)
Services/
  ISystemMetricsProvider.cs       – rozhraní platformně závislých měření
  WindowsMetricsProvider.cs       – GetSystemTimes, GlobalMemoryStatusEx, PerformanceCounter, GetSystemPowerStatus
  MacMetricsProvider.cs           – host_statistics, sysctl, vm_stat, ioreg, pmset, ps
  MetricsService.cs               – smyčka na pozadí (PeriodicTimer), procesy, síť, disky
  ThemeService / SettingsService / DialogService / IconService / ProcessDetails
ViewModels/                       – jedna třída pro každou stránku + ChartData (historie pro grafy)
Views/                            – stránky v AXAML, hlavní okno s NavigationView
Converters/                       – formátování bajtů (KB/MB/GB) a procent
```

Nastavení (interval, motiv, akcent) se ukládá do
`%LOCALAPPDATA%\ActivityMonitor\settings.json` (Windows), nebo do
`~/Library/Application Support/ActivityMonitor/settings.json` (macOS).

## Rozdíly mezi Windows a macOS

| Oblast | Windows | macOS |
|---|---|---|
| CPU celkem | `GetSystemTimes` | `host_statistics(HOST_CPU_LOAD_INFO)` |
| Paměť „použito“ | Celková paměť minus dostupná (`GlobalMemoryStatusEx`) | Stejná definice jako v Monitoru aktivity: aplikační + drátovaná (wired) + komprimovaná paměť. „Volno“ proto zahrnuje i souborovou mezipaměť |
| Swap | Stránkovací soubor: velikost = commit limit − RAM, obsazení z čítače `Paging File\% Usage` (přibližné) | `sysctl vm.swapusage`. Swap se zvětšuje dynamicky, takže „celkem“ se mění |
| Rychlost disků | Čítače `PhysicalDisk` (_Total). Pokud jsou výkonové čítače v systému vypnuté nebo poškozené, ukazuje se 0 (opraví `lodctr /R` spuštěné jako správce) | `ioreg` (IOBlockStorageDriver). `iostat` na macOS neumí oddělit čtení od zápisu. Počítají se i připojené obrazy disků |
| Jednotky | Pevné a vyměnitelné disky | Jen `/` a svazky v `/Volumes`. Na APFS sdílejí svazky jeden kontejner, proto mají stejnou kapacitu i volné místo |
| % CPU a paměť procesů | `Process.TotalProcessorTime` a `WorkingSet64`. U chráněných systémových procesů může přístup selhat, pak je CPU 0 % | `System.Diagnostics.Process` nevidí procesy jiných uživatelů ani roota, proto CPU čas, RSS, počet vláken a cesta pocházejí z `/bin/ps` (má setuid, vidí všechny procesy). Přesnost CPU času je 10 ms |
| Uživatel procesu | Token procesu. U služeb SYSTEM/LOCAL SERVICE se bez práv správce zobrazí „—“ | Z `ps`, vždy k dispozici |
| Ikony procesů | Ikona přímo z .exe | Ikona `.icns` z balíčku `.app`. Aplikace, které mají ikonu jen v Assets.car, a obyčejné binárky mají místo ikony první písmeno názvu |
| Ukončení procesu | Procesy jiných uživatelů a služby jen při spuštění jako správce | Procesy roota a jiných uživatelů nelze ukončit (aplikace se nespouští přes sudo). Zobrazí se chybová hláška |
| Detail procesu | Cestu, čas spuštění a prioritu chráněných procesů nemusí jít přečíst („Nedostupné“) | Čas spuštění a nice hodnota se doplní z `ps` |
| Síť | Statistiky všech rozhraní, kromě loopbacku | Totéž. Skrytá jsou aktivní rozhraní bez IP adresy (awdl0, utunN). MAC adresa Wi-Fi bývá kvůli ochraně soukromí maskovaná (02:00:00:00:00:00) |
| Baterie | `GetSystemPowerStatus`. Odhad zbývajícího času Windows dává jen při běhu na baterii | `pmset -g batt`. Během nabíjení ukazuje čas do nabití. Na stolních Macích se zobrazí „Bez baterie“ |
| Doba provozu | `Environment.TickCount64` (včetně spánku) | `sysctl kern.boottime` |
| Pozadí okna | Mica (Windows 11), Acrylic (Windows 10) | Rozmazané průhledné pozadí (vibrancy) s tónováním |
| Akcent „Systémová“ | Barva zvýraznění Windows | Barva zvýraznění macOS (Nastavení systému → Vzhled) |
