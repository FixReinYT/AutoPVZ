# AutoPVZ for Windows — 1.0 Demo

AutoPVZ is a Windows desktop prototype for semi-automated parcel pickup points. It contains two separate WPF applications:

- **AutoPVZ Admin** — runs the local API, creates demo orders, monitors orders and confirms parcel verification.
- **AutoPVZ Terminal** — customer-facing kiosk UI. It accepts a customer pickup code and a parcel barcode (USB scanners that type text and press Enter are supported).

## Requirements
- Windows 10/11 x64
- No separate .NET installation is required for the published self-contained build.
- For development: .NET 8 SDK and Visual Studio 2022 with the .NET desktop workload.

## Build from source
Open a terminal in the repository root:

```powershell
dotnet publish src/AutoPVZ.Admin/AutoPVZ.Admin.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/Admin
dotnet publish src/AutoPVZ.Terminal/AutoPVZ.Terminal.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/Terminal
```

GitHub Actions also builds both apps on Windows and uploads a ZIP artifact named **AutoPVZ-Windows-x64**.

## First run
1. Start **AutoPVZ.Admin.exe** on the operator's PC. It starts the API on port 5080 and displays the pairing key and LAN address.
2. Allow AutoPVZ through Windows Firewall on a private network if Windows asks.
3. Start **AutoPVZ.Terminal.exe** on the kiosk PC.
4. In Terminal, enter the Admin PC address shown in the Admin window (for the same PC use `http://127.0.0.1:5080`) and the pairing key.
5. The Admin app creates a demo order on first launch. Scan/type its customer code in Terminal, then scan/type its parcel barcode.
6. In Admin, select that order and click **Confirm parcel**. Terminal then offers pickup or refusal.

USB barcode/QR scanners that behave as keyboards work by typing the scanned value into the focused field and sending Enter. A camera QR scanner, real marketplace APIs, real payments and physical conveyor/robot controllers are not included.

## Demo workflow
`Created → Retrieving → AwaitingOperator → ReadyForCustomer → Completed`

A wrong parcel barcode is rejected and logged. The operator can use manual release only after physically checking the parcel.

## Data and network
- Demo orders and event history are stored locally in `%LOCALAPPDATA%\AutoPVZ\state.json`.
- Admin hosts the API on `http://0.0.0.0:5080`; Terminal connects over the local network.
- A pairing key is generated each time Admin starts and is shown in its window.
- Keep this demo on a trusted private LAN. Do not expose port 5080 to the public internet. This is a prototype and is not a production-secure service.

## Important limitations
- All marketplace, payment, conveyor and robot actions are simulations.
- No Wildberries/Ozon integration or official API access is included.
- No real payment is taken.
- No installer or Apple/mobile app is produced; this repository now targets Windows desktop only.
