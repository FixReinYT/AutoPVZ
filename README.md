# AutoPVZ for Windows — scanner-free demo

AutoPVZ is a Windows desktop prototype with three separate applications:

1. **AutoPVZ Server** — local HTTP API, pairing key and LAN address.
2. **AutoPVZ Admin** — operator console for creating demo orders, monitoring the queue and confirming parcel checks.
3. **AutoPVZ Terminal** — customer kiosk for entering a pickup code and parcel barcode.

The ZIP contains three separate EXE launchers and one shared .NET runtime folder. The runtime is not duplicated three times.

## Requirements
- Windows 10/11 x64.
- No separate .NET installation is required; the shared runtime is included in the ZIP.

## Build from source

Publish all projects to the same output directory so the .NET runtime and common framework files are included once:

```powershell
New-Item -ItemType Directory -Force -Path publish/AutoPVZ
dotnet publish src/AutoPVZ.Server/AutoPVZ.Server.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -o publish/AutoPVZ
dotnet publish src/AutoPVZ.Admin/AutoPVZ.Admin.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -o publish/AutoPVZ
dotnet publish src/AutoPVZ.Terminal/AutoPVZ.Terminal.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -o publish/AutoPVZ
```

## First run — one PC

1. Extract the entire ZIP to a normal folder. Do not run EXEs from inside the ZIP.
2. Start `AutoPVZ.Server.exe`. It starts the local API automatically and displays its status, local address and pairing key.
3. Start `AutoPVZ.Admin.exe`. Use address `http://127.0.0.1:5080`, paste the pairing key from Server and click **Подключиться**.
4. Create a test order in Admin.
5. Start `AutoPVZ.Terminal.exe`. Use the same address and key, then click **Проверить связь**.

Keep all files in the extracted folder together. Do not move an EXE out of the folder: it uses the shared runtime files beside it.

## Test without a scanner

A physical QR/barcode scanner is not required.

- In Terminal, enter codes manually in the input field and press Enter or click **Обработать скан**.
- Or click **Подставить код покупателя**, then **Обработать скан**.
- After the order is found, click **Подставить штрихкод посылки**, then **Обработать скан**.
- In Admin, select the order and click **Подтвердить посылку**.
- Terminal detects the confirmation and enables **Подтвердить получение** or **Отказаться от заказа**.

Admin displays both the customer pickup code and parcel barcode when a new order is created. A USB scanner that types text and sends Enter can be connected later, but is optional.

## Two PCs on the same private network

1. Run Server on the operator PC.
2. Copy the LAN address displayed by Server.
3. Allow AutoPVZ Server through Windows Firewall for a Private network only.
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
