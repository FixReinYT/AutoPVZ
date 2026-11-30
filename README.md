# AutoPVZ for Windows — scanner-free demo

AutoPVZ is a Windows desktop prototype with **three separate applications**:

1. **AutoPVZ Server** — starts and displays the local HTTP API, pairing key and LAN address.
2. **AutoPVZ Admin** — operator console for creating demo orders, monitoring the queue and confirming parcel checks.
3. **AutoPVZ Terminal** — customer kiosk for entering a pickup code and parcel barcode.

All three apps are separate EXE files. The server is not hidden inside Admin.

## Requirements
- Windows 10/11 x64
- For development: .NET 8 SDK and Visual Studio 2022 with the .NET desktop workload.
- The published build is self-contained and does not require a separate .NET runtime installation.

## Build from source

```powershell
dotnet publish src/AutoPVZ.Server/AutoPVZ.Server.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/Server
dotnet publish src/AutoPVZ.Admin/AutoPVZ.Admin.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/Admin
dotnet publish src/AutoPVZ.Terminal/AutoPVZ.Terminal.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/Terminal
```

GitHub Actions builds all three apps on a Windows runner and publishes the ZIP artifact **AutoPVZ-Windows-x64**.

## First run — one PC

1. Extract the ZIP.
2. Start `AutoPVZ-Server.exe`. It starts the local API automatically and displays its status, local address and pairing key.
3. Start `AutoPVZ-Admin.exe`. Use address `http://127.0.0.1:5080`, paste the pairing key from Server and click **Подключиться**.
4. Create a test order in Admin. The default demo order is also created on first server launch.
5. Start `AutoPVZ-Terminal.exe`. Use the same address and key, then click **Проверить связь**.

## Test without a scanner

A physical QR/barcode scanner is **not required**.

- In Terminal, enter codes manually in the input field and press Enter or click **Обработать скан**.
- Or click **Подставить код покупателя**, then **Обработать скан**.
- After the order is found, click **Подставить штрихкод посылки**, then **Обработать скан**.
- In Admin, select the order and click **Подтвердить посылку**.
- Terminal detects the confirmation and enables **Подтвердить получение** or **Отказаться от заказа**.

Admin displays both the customer pickup code and parcel barcode when a new order is created. A USB scanner that types text and sends Enter can be connected later, but is optional.

## Two PCs on the same private network

1. Run Server on the operator PC.
2. Copy the LAN address displayed by Server, for example `http://192.168.x.x:5080`.
3. Allow AutoPVZ Server through Windows Firewall for a **Private network** only.
4. Enter that LAN address and the pairing key in Admin and Terminal on the other PC.

## Demo workflow

`Created → Retrieving → AwaitingOperator → ReadyForCustomer → Completed`

Wrong parcel barcodes are rejected. The operator must confirm the parcel before customer pickup can be completed. Manual release is an explicit override and requires the employee to physically check the parcel.

## Data and security

- Orders and event history are stored locally in `%LOCALAPPDATA%\AutoPVZ\state.json` on the computer running Server.
- Server listens on port `5080`.
- A random pairing key is generated when Server starts.
- Keep the demo on a trusted private LAN. Do not expose port 5080 to the public internet.

## Not implemented yet

This is a functional demo foundation, not a production PVZ system. Real Ozon/Wildberries integrations, payment processing, a camera QR reader, conveyor/robot hardware, staff accounts, encrypted remote transport and production database are not included. The "equipment" operation is simulated. No real payment is taken.
