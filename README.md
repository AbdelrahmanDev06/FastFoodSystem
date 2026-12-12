# Smash House POS

Fast food point of sale system - CS 312 project.
C# Windows Forms (.NET 8) + SQL Server LocalDB.

## Documentation
Full project documentation: `Smash House POS - Project Documentation.docx`

## Run
1. Open `FastFoodPOS.sln` in Visual Studio 2022.
2. Press F5. The database (SmashHouseDB) is created automatically on first run from `Database/SmashHouse.sql`.

SQL Server LocalDB is required (installed with Visual Studio).

## Accounts
| User | Password | Role |
|---|---|---|
| admin | admin123 | Admin |
| cash | cash123 | Cashier |
| kitchen | kitchen123 | Chef |

## Kitchen link (network)
1. Log in as `kitchen` - the kitchen screen starts a TCP server (default port 5050).
2. Run a second instance and log in as `cash` or `admin`, open Kitchen Link and connect to the kitchen PC IP and port.
3. New orders are sent to the kitchen over TCP; status updates come back to the cashier. Orders made while offline are queued and sent after reconnecting.

## Features
- New order with categories, add-ons and receipt
- Kitchen display (TCP server, multithreaded client handling)
- Kitchen link on the cashier side (async TCP client, offline queue)
- Order history (void / restore / reprint)
- Menu manager
- Reports with charts (GDI+) and CSV export
- Audit log
