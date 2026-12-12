<div align="center">

# Modern Development Tools

## CS 312

## Team 32

</div>

---

# Smash House POS

**Contents:**
[A. Problem Definition & Requirements](#a-problem-definition--requirements) ·
[B. Technical Documentation](#b-technical-documentation) ·
[C. Detailed Documentation (screens, events, charts, database, networking)](#c-detailed-documentation)

Full documentation also as: [Word (.docx)](Smash%20House%20POS%20-%20Project%20Documentation.docx) · [PDF](Smash%20House%20POS%20-%20Project%20Documentation.pdf)

---

## A. Problem Definition & Requirements

### Project Name

**Smash House POS** - a point-of-sale and kitchen order system for a fast-food restaurant.

### Project Description

Smash House POS is a Windows desktop application built in C# with Windows Forms on .NET 8, backed by a SQL Server LocalDB database. It covers the full life of an order: the cashier builds the order and takes payment, the program saves it and prints a receipt, the kitchen receives it over the network (TCP) and reports back when it is cooking and when it is ready, and the manager reviews sales through reports and charts.

The same program runs in two roles. A cashier or admin login opens the **POS**; a chef login opens the **Kitchen Server**. The two talk over TCP, so the kitchen can run on the same PC or on another PC in the restaurant's network.

### Problem Definition

Small fast-food restaurants often take orders on paper or on a basic cash register. This causes four practical problems:

- **Slow, error-prone ordering.** The cashier writes items and extras by hand and calculates totals and tax manually, so mistakes in prices and change are common.
- **Weak communication with the kitchen.** Paper tickets get lost, arrive out of order, or are hard to read. The cashier does not know when an order is being prepared or when it is ready to serve.
- **No reliable sales record.** Without a database there is no history of orders, no way to void or reprint one, and no audit trail of who changed what.
- **No insight for the manager.** Daily revenue, best-selling items and revenue per category have to be counted by hand, so decisions about the menu and prices are guesswork.

### Project Objectives

1. Make ordering fast and correct: menu tiles, extras, and automatic subtotal, 14% tax and total.
2. Send every order to the kitchen instantly over the network, and send its status (cooking, ready) back to the cashier who placed it.
3. Never lose a sale: save every order in the database first, and queue it if the kitchen is offline, then send it automatically when the connection returns.
4. Keep a complete, searchable sales record with void, restore, reprint and an audit log of important actions.
5. Give the manager clear reports: summary figures, a daily sales bar chart, a revenue-by-category pie chart and a best-sellers list, with CSV export.
6. Keep the interface responsive at all times by running network and long database work in the background (threads, tasks and async / await).
7. Handle errors safely: validate input, show clear messages for database and network problems, and never crash on a lost connection.

### Target Users & Main Actors

| Actor | Role in the restaurant | What they can do in the program | Sample account |
|---|---|---|---|
| **Admin** (manager) | Runs the restaurant | Everything a cashier can do, plus Menu manager, Reports and Audit log | `admin` / `admin123` |
| **Cashier** | Takes orders at the counter | New order, checkout, receipt, Order history (void / restore / reprint), Kitchen link | `cash` / `cash123` |
| **Chef** | Prepares orders in the kitchen | Kitchen Server: receive tickets, mark *cooking* and *ready*, broadcast messages to cashiers | `kitchen` / `kitchen123` |

The accounts are created by `Database/SmashHouse.sql`. Passwords are case-sensitive.

### Main Functional Requirements

| # | Requirement |
|---|---|
| FR-1 | Log in with a username and password; open the screens allowed for the user's role and hide the rest. |
| FR-2 | Build an order from menu tiles, with category filter, live search, extras (add-ons) and quantity per line. |
| FR-3 | Calculate subtotal, 14% tax and total automatically; choose Cash or Card; confirm and save the order. |
| FR-4 | Show and reprint a receipt drawn with GDI+, and save it as an image. |
| FR-5 | Search order history by date range, payment type and order number; void, restore, delete and reprint orders. |
| FR-6 | Manage menu items, categories and add-ons (add, update, delete) with input validation and database rules. |
| FR-7 | Produce reports for a date range: summary cards, daily sales bar chart, revenue-by-category pie chart, best sellers, CSV export. Long work runs in the background with a progress bar and Cancel. |
| FR-8 | Record important actions in an audit log, and demonstrate a database transaction with commit and rollback. |
| FR-9 | Run a kitchen TCP server that accepts many cashiers at once and shows each order as a ticket card. |
| FR-10 | Send each order to the kitchen; queue orders while the kitchen is offline and send them when it reconnects. |
| FR-11 | Send status updates (preparing, ready) and free text messages between the kitchen and the cashiers. |
| FR-12 | Keep the connection checked with a heartbeat, and handle disconnects, timeouts and invalid data without crashing. |

---

## B. Technical Documentation

### Main Project Modules & Features

| Module | Main files | Features |
|---|---|---|
| Login & session | `LoginForm`, `Session.cs` | Login against the Users table, role (Admin / Cashier / Chef), show-password option |
| Main window | `MainForm` | Menu bar, toolbar, side buttons per screen, status bar with user, kitchen link state and clock |
| Ordering | `OrderForm`, `MenuTile.cs`, `Models.cs` | Menu tiles, search and category filter, extras, quantity, totals with tax, Cash / Card, checkout |
| Receipt | `ReceiptForm`, `ReceiptRenderer.cs` | Receipt drawn with GDI+, reprint, save as image |
| Order history | `HistoryForm` | Filters (date, payment, order #), DataGridView, void / restore / delete / reprint |
| Menu manager | `MenuManagerForm` | CRUD for items, categories and add-ons with `BindingSource` + DataGridView, search, validation |
| Reports | `ReportsForm` | Summary cards, bar chart and pie chart drawn with GDI+, best sellers, CSV export, progress bar and Cancel |
| Audit log | `AuditForm` | Latest actions, transaction demo (Apply (Commit) / Test rollback) |
| Data access | `Db.cs`, `Database/SmashHouse.sql` | ADO.NET (`SqlConnection`, `SqlCommand`, parameters, transactions), database setup script, error messages per SQL error |
| Kitchen link (client) | `KitchenLink.cs`, `KitchenClient.cs`, `KitchenLinkForm` | Async TCP client, auto-connect, pending order queue, history, messages to the kitchen |
| Kitchen Server | `Kitchen/KitchenForm.cs`, `Kitchen/KitchenTcpServer.cs` | TCP server, ticket cards, preparing / ready, broadcast, connected cashiers list, log file |
| Shared protocol | `Protocol.cs` | Message types, JSON messages with length-prefixed framing |
| Look & drawing | `Theme.cs`, `Gfx.cs`, `DoubleBufferedPanel.cs`, `Fmt.cs`, `AboutForm` | Shared colours and styles, drawing helpers, flicker-free panels, formatting |

### Technologies Used

| Item | Value |
|---|---|
| Language / UI | C#, Windows Forms, GDI+ |
| Framework | .NET 8 (`net8.0-windows`) |
| IDE | Visual Studio 2022 |
| Database | SQL Server LocalDB (`(localdb)\MSSQLLocalDB`), database `SmashHouseDB` |
| Data access | ADO.NET with `Microsoft.Data.SqlClient` 5.2.2 (NuGet) |
| Networking | `TcpListener` / `TcpClient`, JSON (`System.Text.Json`) with 4-byte length-prefixed frames |
| Concurrency | `Task`, `async` / `await`, a dedicated background `Thread`, `lock`, `SemaphoreSlim`, `Interlocked`, `CancellationTokenSource`, `IProgress<int>` |

### Project Structure

```
FastFoodPOS.sln                  Visual Studio solution
FastFoodPOS.csproj               Project file (.NET 8 Windows Forms, NuGet reference)
Program.cs                       Start-up: database setup, login, opens POS or Kitchen Server
*Form.cs / *.Designer.cs / *.resx   Windows Forms screens
Db.cs, Session.cs, Models.cs     Data access, logged-in user, data classes
Protocol.cs, KitchenClient.cs, KitchenLink.cs   Network client side
Kitchen/KitchenForm.cs, Kitchen/KitchenTcpServer.cs   Kitchen Server (network server side)
Theme.cs, Gfx.cs, ReceiptRenderer.cs, MenuTile.cs, DoubleBufferedPanel.cs, Fmt.cs   Look and drawing
Database/SmashHouse.sql          Database script (tables, constraints, sample data)
docs/images/                     Screenshots and diagrams used in this README
```

**Configuration and resources:** the connection string is in `Db.cs` (`Db.ConnectionString`). `Database/SmashHouse.sql` is copied to the output folder on every build (`CopyToOutputDirectory` in the `.csproj`), and the program runs it from there. No `App.config` is needed.

### Build & Run Instructions

**Requirements**

- Windows 10 or 11.
- Visual Studio 2022 (17.8 or later) with the **.NET desktop development** workload (includes the .NET 8 SDK).
- **SQL Server Express LocalDB**. It is usually installed with Visual Studio; if not, add it in Visual Studio Installer → Modify → Individual components → *SQL Server Express LocalDB*.
- Internet on the first build, so NuGet can restore `Microsoft.Data.SqlClient`.

**Build and run**

1. Clone or download this repository.
2. Open `FastFoodPOS.sln` in Visual Studio.
3. Choose **Build → Build Solution** (Ctrl+Shift+B). NuGet packages are restored automatically.
4. Press **F5** (Debug → Start Debugging).
5. On the first start the program creates the database (see below), then shows the login screen.
6. Log in with one of the accounts in [Target Users & Main Actors](#target-users--main-actors).

**Running the POS and the Kitchen Server together (two instances)**

The POS and the Kitchen Server are the same program, so run it twice:

1. Start the first instance with **F5** and log in as the chef (`kitchen` / `kitchen123`). The Kitchen Server opens.
2. Start a second instance: in Solution Explorer right-click the **FastFoodPOS** project → **Debug** → **Start New Instance**. (Or run `bin\Debug\net8.0-windows\FastFoodPOS.exe` directly.)
3. Log in as the cashier (`cash` / `cash123`) or the admin (`admin` / `admin123`). The POS connects to the kitchen automatically.

### Database Setup Instructions

**Automatic (default):** nothing to do. Every time the program starts, `Db.Initialize()` connects to `(localdb)\MSSQLLocalDB` and runs `Database/SmashHouse.sql`. The script is safe to run again:

- it creates the database `SmashHouseDB` only if it does not exist,
- it creates each of the 8 tables only if it does not exist,
- it inserts the sample data (categories, menu items, add-ons, users, about two weeks of orders, kitchen tickets, audit entries) only into empty tables.

**Manual (optional):** open `Database/SmashHouse.sql` in Visual Studio (View → SQL Server Object Explorer) or SQL Server Management Studio, connect to `(localdb)\MSSQLLocalDB`, and execute the script.

**Reset to the sample data:** close the program, delete the `SmashHouseDB` database (SQL Server Object Explorer → right-click → Delete), and start the program again. It will be created from the script.

**Connection string** (`Db.cs`):

```
Server=(localdb)\MSSQLLocalDB;Database=SmashHouseDB;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=30;
```

**If the database cannot be opened,** the program shows a message and exits. Check that LocalDB is installed and running from a command prompt:

```
sqllocaldb info
sqllocaldb start MSSQLLocalDB
```

### Server Startup Instructions

1. Start the program and log in as the chef (`kitchen` / `kitchen123`).
2. The **Kitchen Server** window opens and the server **starts automatically on port 5050**. The log shows *Server listening on port 5050*.
3. The top of the window shows this PC's IPv4 address(es). Cashiers on other PCs use one of these addresses to connect.
4. To use another port: press **Stop server**, type the port (1 - 65535) and press **Start server**. If the port is already in use, a message says so.
5. The server writes every event to the on-screen log and to `kitchen-server.log` in the program's folder.

### Client Connection Instructions

1. Start the program and log in as a cashier (`cash` / `cash123`) or the admin (`admin` / `admin123`).
2. The POS **connects automatically** to `127.0.0.1`, port `5050` (or to the address last used in this session). The status bar shows *connected* in green, or *offline* in red with the number of queued orders.
3. To connect manually or to another PC: open **Kitchen link**, type the kitchen PC's address and the port, and press **Connect**. Press **Disconnect** to close the connection.
4. Place an order (**New order → Checkout**). It appears as a ticket on the Kitchen Server. If the kitchen is offline the order is queued and sent automatically when you connect again.
5. When the chef presses **Start cooking** and **Mark READY**, the cashier's status bar turns gold with a sound, and Kitchen link records it. Kitchen link can also send a text message to the kitchen.

### Required IP Address & Port Configuration

| Setting | Value |
|---|---|
| Protocol | TCP |
| Default port | **5050** (changeable on both sides, 1 - 65535; both sides must use the same port) |
| Server listens on | All network cards of the kitchen PC (`IPAddress.Any`) |
| Same PC (two instances) | Client address **`127.0.0.1`**, port **5050** - works with no extra setup |
| Two PCs on one network | Client address = the kitchen PC's IPv4 address shown at the top of the Kitchen Server (for example `192.168.1.20`), port **5050** |

**Firewall (two PCs only):** the first time the server starts, Windows may ask to allow network access - choose **Allow** for private networks. Or add the rule yourself from an Administrator command prompt on the kitchen PC:

```
netsh advfirewall firewall add rule name="Smash House Kitchen" dir=in action=allow protocol=TCP localport=5050
```

### Description of Multithreading & Asynchronous Programming Features

- **Server accept loop** runs on the thread pool (`Task.Run` + `AcceptTcpClientAsync`), so the kitchen window never freezes while waiting for cashiers.
- **One async handler per connected cashier**, so a slow cashier never holds up the others.
- **A dedicated background thread** (*Kitchen heartbeat*) wakes every 15 seconds to PING all cashiers and refresh the list.
- **Client receive loop** (`Task.Run`) listens for kitchen messages all the time and answers PING with PONG.
- **async / await** for connect (5 s timeout), send (3 s) and disconnect (2 s), so the POS stays responsive.
- **Broadcast with `Task.WhenAll`** sends to all cashiers in parallel.
- **Reports and CSV export** run asynchronously with `IProgress<int>` for a live progress bar and `CancellationTokenSource` for a working **Cancel** button.
- **Thread safety:** `lock` around shared lists and counters, a `SemaphoreSlim` write lock per connection, `Interlocked` IDs, `volatile` flags, and UI updates moved to the UI thread with `InvokeRequired` / `BeginInvoke`.

Full details: [C.5 Networking and Threads](#c5-networking-and-threads).

### Description of Network Application Features

- **Client-server over TCP:** one Kitchen Server, any number of cashier POS clients, on the same PC or across the network.
- **Message protocol:** JSON messages (HELLO, ORDER, ACK, PREPARING, READY, MSG, PING / PONG, SHUTDOWN, BYE, ERROR) sent as frames with a 4-byte length prefix, so messages are never split or merged.
- **Order flow:** the order is saved in the database first, then sent to the kitchen; the kitchen confirms with ACK and later sends PREPARING and READY to the cashier who placed it.
- **Offline queue:** orders made while the kitchen is unreachable are queued and sent automatically on reconnect.
- **Messages:** the chef can broadcast a message to all cashiers; a cashier can send a note to the kitchen.
- **Reliability:** heartbeat, timeouts, clean shutdown (SHUTDOWN / BYE), validation of incoming data, and a server log file.

### Exception Handling & Reliability

- Database errors (`SqlException`) are translated into clear messages by SQL error number (duplicate value, broken rule, missing value, value too long, invalid format, missing table, cannot open database) in `Db.ShowError`.
- Input is validated before saving (required fields, numeric prices, port range), and the server rejects invalid orders with an ERROR reply.
- Network errors are caught by type (`SocketException`, `IOException`, `TimeoutException`, `ObjectDisposedException`, `JsonException`, `InvalidDataException`) and shown as a readable reason in the log; a lost connection never crashes the program.
- Orders are saved before they are sent, so a network problem can never lose a sale.

### Quick Test Scenario

1. Instance 1: log in as `kitchen` - the Kitchen Server starts on port 5050.
2. Instance 2: log in as `cash` - the status bar shows the kitchen as connected.
3. **New order**: add items with extras → **Checkout** → the receipt opens, and a ticket appears in the kitchen.
4. Kitchen: **Start cooking**, then **Mark READY** - the cashier's status bar shows each update.
5. Stop the Kitchen Server and place another order - it is queued. Start the server and press **Connect** in Kitchen link - the queued order is delivered.
6. Log out and log in as `admin` - open **Reports**, press **Generate**, try **Export orders (CSV)**; open **Menu manager** and **Audit log** (try *Test rollback*).

---

## C. Detailed Documentation

The sections below describe every screen (with screenshots), the events, the visualisation, the database design and the networking and threads in detail.

### C.1 GUI Screens

The interface has 11 screens. All POS screens share one look through Theme.Apply(): a light page colour, white panels, flat buttons, a red accent for the main action of each screen, and grids with soft row selection. Screens a role cannot use are hidden, not just disabled.

| Screen         | Opened from                                 | Available to   |
|----------------|---------------------------------------------|----------------|
| Login          | Program start                               | Everyone       |
| Main window    | After login                                 | Admin, Cashier |
| New order      | Main window, Ctrl+N                         | Admin, Cashier |
| Receipt        | After checkout, or Reprint in Order history | Admin, Cashier |
| Order history  | Main window, Ctrl+H                         | Admin, Cashier |
| Menu manager   | Main window                                 | Admin          |
| Reports        | Main window, Ctrl+R                         | Admin          |
| Audit log      | Main window                                 | Admin          |
| Kitchen link   | Main window                                 | Admin, Cashier |
| Kitchen Server | After login as Chef                         | Chef           |
| About          | Help menu, F1                               | Admin, Cashier |

#### C.1.1 Login screen

A small fixed window with the Smash House title, **Username** and **Password** boxes, a **Show password** check box, and **Log in** / **Cancel** buttons. Empty fields show a warning. A wrong username or password shows a message, clears the password box and puts the cursor back in it. The password check is case-sensitive. The role stored for the user decides which window opens next.

<p align="center"><img src="docs/images/login.jpg" width="320" alt="Login screen"></p>

<p align="center"><em>Login screen: username, password, Show password check box, Log in / Cancel.</em></p>

**Login accounts.** These accounts are created by the SmashHouse.sql script. The role stored for each one decides which window opens after login.

| **Username** | **Password** | **Role** | **Opens**                                    |
|--------------|--------------|----------|----------------------------------------------|
| admin        | admin123     | Admin    | POS with Menu manager, Reports and Audit log |
| cash         | cash123      | Cashier  | POS: orders, history, Kitchen link           |
| kitchen      | kitchen123   | Chef     | Kitchen Server                               |

#### C.1.2 Main window

The hub of the POS. It has a menu bar (**File**, **Go to**, **Help**), a toolbar, a side panel of buttons for each screen, and a welcome message. The status bar shows the logged-in user and role, the kitchen connection state (green *connected* or red *offline* with the number of queued orders) and a clock. When the kitchen sends news (order preparing, order ready, a message) the kitchen label turns gold for 8 seconds and a sound plays. **Log out** returns to the login screen.

#### C.1.3 New order screen

The main working screen for the cashier.

- **Left side:** a category filter (All, Burgers, Sides, Drinks, Desserts), a live search box, and the menu as large tiles. Each tile shows the item name and price and has a coloured stripe for its category. Only items marked *available* appear.

- **Extras panel:** check boxes for the add-ons (Bacon, Extra cheese, Extra sauce, Large size, each with its price) and a quantity box. They apply to the line selected in the cart.

- **Right side:** the current order grid (item, extras, qty, unit price, total), **Extras...**, **Remove** and **Clear** buttons, Subtotal, Tax (14%) and Total, the payment choice (Cash / Card), and the **Checkout** button.

Checkout asks for confirmation, saves the order, sends it to the kitchen and opens the receipt. Shortcuts: Ctrl+F search, Ctrl+Enter checkout, Delete removes a line, Esc closes (with a warning if the cart is not empty).

<p align="center"><img src="docs/images/new-order.jpg" width="800" alt="New order screen"></p>

<p align="center"><em>New order screen: menu tiles with category stripes, the extras panel, and the current order with Subtotal, Tax (14%), Total, payment choice and Checkout.</em></p>

#### C.1.4 Receipt screen

Shows the receipt as a paper slip: the burger logo, restaurant name, order number, date and time, payment method, each line with its extras, subtotal, tax and total. A voided order shows a red *VOID* stamp across the items. **Save as image...** exports the receipt as a PNG.

<p align="center"><img src="docs/images/receipt.jpg" width="300" alt="Receipt screen"></p>

<p align="center"><em>Receipt screen: order #211 drawn with GDI+ (logo, items, subtotal, tax, total). Save as image... exports it as PNG.</em></p>

#### C.1.5 Order history screen

Filters orders by date range (From / To), payment (All, Cash, Card) and order number. The top grid lists the matching orders with subtotal, tax, total, payment and status; voided orders are grey and struck through. The bottom grid shows the items of the selected order. A summary line gives the number of paid orders and the revenue. Buttons: **Reprint receipt**, **Void / Restore**, and **Delete order** (admin only).

<p align="center"><img src="docs/images/order-history.jpg" width="800" alt="Order history screen"></p>

<p align="center"><em>Order history screen: date, payment and order-number filters, the orders grid, the items of the selected order, and Reprint / Void / Delete buttons.</em></p>

#### C.1.6 Menu manager screen (admin)

Three tabs, each with a grid on one side and a details form on the other:

- **Menu items:** filter by category and search by name; edit name, price, category and *Available on the order screen*; **Add**, **Update**, **Delete**, **Clear**.

- **Categories:** add, rename and delete categories. A category that still has items cannot be deleted.

- **Add-ons:** add, update and delete extras and their prices.

Inputs are checked before saving: the name is required (up to 100 characters), the price must be a number greater than zero, and a category must be chosen. Price boxes accept only digits and one decimal point.

<p align="center"><img src="docs/images/menu-manager.jpg" width="800" alt="Menu manager screen"></p>

<p align="center"><em>Menu manager screen (Menu items tab): grid with search and category filter, and the Item details form with Add, Update, Delete and Clear.</em></p>

#### C.1.7 Reports screen (admin)

A date range (up to 31 days) and a **Generate** button (also F5). It shows four summary cards (Orders, Revenue, Average order, Items sold), a line with the top category, largest order and number of voided orders, a **Daily sales** bar chart, a **Revenue by category** pie chart, and a **Best sellers** grid with the top 5 items. A bottom bar shows a progress bar and percentage, a **Cancel** button, and **Export orders (CSV)**.

<p align="center"><img src="docs/images/reports.jpg" width="800" alt="Reports screen"></p>

<p align="center"><em>Reports screen: summary cards, the Daily sales bar chart and Revenue by category pie chart (both drawn with GDI+), the Best sellers grid, and the progress bar with Cancel and Export orders.</em></p>

#### C.1.8 Audit log screen (admin)

Lists the newest 200 actions (time, user, action), such as orders placed, voided, restored or deleted, and menu changes. The top panel is a transaction demo: choose a category and a percentage, then **Apply (Commit)** changes the prices and logs it, while **Test rollback** makes the second command fail on purpose so the price change is undone. A message shows the total price before, inside and after the transaction.

<p align="center"><img src="docs/images/audit-log.jpg" width="700" alt="Audit log screen"></p>

<p align="center"><em>Audit log screen: newest actions first, and the transaction demo (Apply (Commit) / Test rollback) at the top.</em></p>

#### C.1.9 Kitchen link screen

The cashier's side of the network connection. It has the server address and port (default 127.0.0.1 : 5050), **Connect** and **Disconnect** buttons, the state (Connecting / Connected / Disconnected) and the count of queued and sent orders. Below are a box to send a text message to the kitchen and the full communication history. The window is not modal, so the cashier can keep it open while taking orders.

<p align="center"><img src="docs/images/kitchen-link-connected.jpg" width="700" alt="Kitchen link connected"></p>

<p align="center"><em>Kitchen link, connected: the status is green, the queue is empty, and the history shows the connection and the kitchen’s welcome message.</em></p>

<p align="center"><img src="docs/images/kitchen-link-disconnected.jpg" width="700" alt="Kitchen link disconnected"></p>

<p align="center"><em>Kitchen link, kitchen not reachable: the connection is refused, so order #211 is queued (Queued orders: 1) and sent when the connection returns.</em></p>

#### C.1.10 Kitchen Server screen (chef)

The kitchen display. The top bar has the port, **Start server**, **Stop server**, the listening state and this PC's IP addresses (for cashiers on other PCs). The centre is a board of ticket cards. Each card shows the order number, its age and state, the items with extras, and one action button: **Start cooking**, then **Mark READY**. The header colour changes with age: grey under 5 minutes, gold under 12, red after that. The right panel lists connected cashiers, a box to broadcast a message to all cashiers, and the server log. The window title shows the number of open tickets.

<p align="center"><img src="docs/images/kitchen-server.jpg" width="800" alt="Kitchen Server screen"></p>

<p align="center"><em>Kitchen Server screen: listening on port 5050, ticket card for order #212 with the Start cooking button, the connected cashier, and the server log.</em></p>

#### C.1.11 About screen

Shows the drawn logo, the application name, version, course and the technologies used.

### C.2 Events

The application is event-driven: every action starts from a Windows Forms event handler, and the network layer raises its own custom events that the forms subscribe to. Three kinds of events are used.

#### C.2.1 Control events (user actions)

| Screen         | Event                                | Handler                                                                        | What it does                                                                              |
|----------------|--------------------------------------|--------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------|
| Login          | Click                                | btnLogin_Click                                                                 | Checks the fields, calls Session.TryLogin, closes with DialogResult.OK on success         |
| Login          | CheckedChanged                       | chkShow_CheckedChanged                                                         | Shows or hides the password characters                                                    |
| Main           | Load                                 | MainForm_Load                                                                  | Hides buttons by role, fills the status bar, starts auto-connect to the kitchen           |
| Main           | Click (menu, toolbar, side buttons)  | NewOrder_Click, History_Click, Reports_Click, Kitchen_Click, LogOut_Click, ... | One handler is shared by the menu item, toolbar button and side button of the same screen |
| New order      | Click on a MenuTile                  | Tile_Click                                                                     | Adds the item to the cart, or raises the quantity of the same line                        |
| New order      | MouseEnter / MouseLeave              | Tile_MouseEnter / Tile_MouseLeave                                              | Shows the item, price and category in the hint line                                       |
| New order      | TextChanged                          | txtSearch_TextChanged                                                          | Filters the menu as the cashier types                                                     |
| New order      | SelectedIndexChanged                 | cmbCategory_SelectedIndexChanged                                               | Filters the menu by category                                                              |
| New order      | SelectionChanged                     | dgvCart_SelectionChanged                                                       | Loads the extras and quantity of the selected line                                        |
| New order      | CheckedChanged (created at run time) | Extra_CheckedChanged                                                           | Recalculates the line price with the chosen extras                                        |
| New order      | ValueChanged                         | numQty_ValueChanged                                                            | Changes the quantity of the selected line                                                 |
| New order      | Click                                | btnCheckout_Click (async)                                                      | Saves the order in a transaction, sends it to the kitchen, opens the receipt              |
| New order      | FormClosing                          | OrderForm_FormClosing                                                          | Cancels closing if the cart has items and the user says No                                |
| Order history  | CheckedChanged                       | Payment_CheckedChanged                                                         | Reloads the list for Cash / Card / All                                                    |
| Order history  | KeyPress                             | txtOrderId_KeyPress                                                            | Accepts digits only                                                                       |
| Order history  | CellFormatting                       | dgvOrders_CellFormatting                                                       | Paints voided orders grey and struck through                                              |
| Menu manager   | KeyPress                             | PriceBox_KeyPress                                                              | Accepts digits and one decimal point                                                      |
| Menu manager   | Click                                | btnItemAdd_Click, btnItemUpdate_Click, btnCategoryDelete_Click, ...            | Insert, update and delete with validation                                                 |
| Reports        | Click                                | btnGenerate_Click, btnExport_Click, btnCancelOperation_Click                   | Run or cancel a background operation                                                      |
| Reports        | Paint                                | pnlBar_Paint, pnlPie_Paint                                                     | Draw the charts (see C.3)                                                             |
| Receipt        | Paint / Click                        | pnlPaper_Paint, btnSaveImage_Click                                             | Draw the receipt, save it as PNG                                                          |
| Kitchen Server | Click                                | btnStart_Click, btnStop_Click, btnBroadcast_Click, Action_Click                | Start or stop the server, broadcast, move a ticket to cooking or ready                    |
| Kitchen link   | Click / KeyDown                      | btnConnect_Click, btnSend_Click                                                | Connect to the kitchen, send a message (Enter also sends)                                 |

#### C.2.2 Keyboard and timer events

KeyPreview = true lets each form catch keys before its controls do.

| Key                      | Where                   | Action                                     |
|--------------------------|-------------------------|--------------------------------------------|
| F1                       | Main window             | About                                      |
| Ctrl+N / Ctrl+H / Ctrl+R | Main window             | New order / Order history / Reports        |
| Ctrl+F / Ctrl+Enter      | New order               | Search / Checkout                          |
| Delete                   | Cart grid               | Remove line                                |
| F5                       | Reports, Kitchen Server | Generate report / refresh the cashier list |
| Esc                      | Most dialogs            | Close                                      |

Timers raise Tick events: tmrClock updates the clock in the status bar, tmrNote returns the kitchen label to normal 8 seconds after a notification, and tmrAge in the Kitchen Server recolours ticket headers every 10 seconds.

#### C.2.3 Custom events (publisher / subscriber)

The network classes publish C# events and the forms subscribe to them, so the network code never touches a form directly.

| Publisher        | Event                              | Subscriber                | Reaction                                                          |
|------------------|------------------------------------|---------------------------|-------------------------------------------------------------------|
| KitchenClient    | Log, StateChanged, MessageReceived | KitchenLink               | Records history, forwards state, interprets kitchen messages      |
| KitchenLink      | Changed                            | MainForm, KitchenLinkForm | Update connection state and queue counts                          |
| KitchenLink      | HistoryAdded                       | KitchenLinkForm           | Append a line to the communication history                        |
| KitchenLink      | Notification                       | MainForm                  | Gold status label and sound for *preparing*, *ready* and messages |
| KitchenTcpServer | Log, ClientsChanged, OrderReceived | KitchenForm               | Server log, cashier list, a new ticket card                       |

Forms unsubscribe in FormClosed, so a closed form never receives an event. Because these events fire on background threads, each form passes the work to the UI thread through its UI() helper (InvokeRequired + BeginInvoke), explained in C.5.

### C.3 Visualisation

All visuals are drawn by our own code with GDI+ (System.Drawing) inside Paint handlers. No chart library is used. Drawing uses anti-aliasing, and the drawing panels are double-buffered (DoubleBufferedPanel) so they do not flicker when resized.

#### C.3.1 Daily sales bar chart (Reports)

One bar per day in the chosen range (up to 31 days), showing that day's revenue including tax, from paid orders only.

- **Scale:** the highest day is rounded up to a clean axis maximum (NiceMax: steps of 1, 2, 4, 6, 8, 10 times a power of ten), with 4 horizontal grid lines and value labels on the left.

- **Highlight:** the best day is drawn in the red accent colour with its value above the bar; all other bars are dark grey.

- **Labels:** dates (dd/MM) under the bars. When there are many days only every few labels are drawn so they never overlap.

- **Empty range:** days with no sales still appear as empty slots, and a range with no sales shows *No sales in this period*.

**What it tells the manager:** which days are busiest and whether sales are rising or falling over the period.

#### C.3.2 Revenue by category pie chart (Reports)

A pie with one slice per category, sized by revenue including tax. Each category has a fixed colour that is used everywhere in the app (Burgers red, Sides blue, Drinks green, Desserts gold), the same colour as the stripe on its menu tiles. Slices start at 12 o'clock and are separated by white edges. Slices large enough show their percentage inside; a legend beside the pie lists every category with its amount and percentage.

**What it tells the manager:** which part of the menu brings in the money.

#### C.3.3 Summary cards and Best sellers (Reports)

Four large numbers (Orders, Revenue, Average order, Items sold) give the period at a glance. A line under them adds the top category, the largest order and the number of voided orders. The **Best sellers** grid lists the top 5 items by quantity with their revenue.

#### C.3.4 Drawn receipt

ReceiptRenderer draws the receipt like a printed slip: logo, centred title, dashed separators, right-aligned prices in a fixed-width font, and a bold total. A voided order gets a semi-transparent red *VOID* stamp rotated -18 degrees across the items. The same code draws on screen and into a bitmap, so **Save as image** produces exactly what the cashier sees.

#### C.3.5 Other visual elements

- **Logo:** Gfx.DrawBurger draws the burger logo from shapes (bun, cheese, patty, lettuce, seeds). It is used on the receipt and the About screen.

- **Menu tiles:** MenuTile is a custom button with a coloured category stripe on its left edge.

- **Kitchen tickets:** the ticket header colour shows waiting time (grey under 5 minutes, gold under 12, red after), so late orders stand out.

- **Order history:** voided orders are greyed and struck through.

- **Status colours:** green for connected or listening, red for offline or stopped, gold for a new kitchen notification.

### C.4 Database Design

The database SmashHouseDB runs on SQL Server LocalDB and has 8 tables. It is created by Database/SmashHouse.sql, which Db.Initialize() runs at start-up batch by batch (split on GO). Every CREATE TABLE and every sample-data insert is guarded with IF ... IS NULL / IF NOT EXISTS, so the script is safe to run on every start and never duplicates data.

<p align="center"><img src="docs/images/erd.png" width="800" alt="Entity relationship diagram · 8 tables, 4 relationships"></p>

<p align="center"><em>Entity relationship diagram · 8 tables, 4 relationships</em></p>

OrderLines is the centre of the design: it joins each order to the menu items it contains. Users, AddOns and AuditLog stand alone; AuditLog stores the user name as text so log rows survive if a user is removed.

#### C.4.1 Tables

**Categories** - menu groups.

| Column       | Type         | Rules            |
|--------------|--------------|------------------|
| CategoryID   | INT IDENTITY | Primary key      |
| CategoryName | NVARCHAR(50) | Not null, unique |

**MenuItems** - what can be sold.

| Column     | Type          | Rules                                                             |
|------------|---------------|-------------------------------------------------------------------|
| ItemID     | INT IDENTITY  | Primary key                                                       |
| ItemName   | NVARCHAR(100) | Not null, unique                                                  |
| Price      | DECIMAL(10,2) | Not null, CHECK Price \> 0                                        |
| CategoryID | INT           | Not null, FK to Categories                                        |
| Available  | BIT           | Not null, default 1 (hides the item from the order screen when 0) |

**AddOns** - extras that can be added to a line.

| Column    | Type          | Rules                      |
|-----------|---------------|----------------------------|
| AddOnID   | INT IDENTITY  | Primary key                |
| AddOnName | NVARCHAR(50)  | Not null, unique           |
| Price     | DECIMAL(10,2) | Not null, CHECK Price \> 0 |

**Users** - login accounts.

| Column   | Type         | Rules                                           |
|----------|--------------|-------------------------------------------------|
| UserID   | INT IDENTITY | Primary key                                     |
| UserName | NVARCHAR(50) | Not null, unique                                |
| Password | NVARCHAR(50) | Not null (compared case-sensitively at login)   |
| Role     | NVARCHAR(20) | Not null, CHECK in ('Admin', 'Cashier', 'Chef') |

**Orders** - one row per sale.

| Column    | Type                | Rules                                                 |
|-----------|---------------------|-------------------------------------------------------|
| OrderID   | INT IDENTITY(100,1) | Primary key, numbers start at 100                     |
| OrderDate | DATETIME            | Not null, default GETDATE()                           |
| Payment   | NVARCHAR(10)        | Not null, CHECK in ('Cash', 'Card')                   |
| Status    | NVARCHAR(10)        | Not null, default 'Paid', CHECK in ('Paid', 'Voided') |

**OrderLines** - the items of each order.

| Column      | Type          | Rules                                        |
|-------------|---------------|----------------------------------------------|
| LineID      | INT IDENTITY  | Primary key                                  |
| OrderID     | INT           | Not null, FK to Orders, ON DELETE CASCADE    |
| ItemID      | INT           | Not null, FK to MenuItems                    |
| Qty         | INT           | Not null, CHECK between 1 and 99             |
| UnitPrice   | DECIMAL(10,2) | Not null, the item price at the time of sale |
| ExtrasText  | NVARCHAR(200) | Null, names of the chosen extras             |
| ExtrasPrice | DECIMAL(10,2) | Not null, default 0                          |

**KitchenTickets** - a stored copy of a kitchen ticket's text, one per order. The script creates it with sample tickets; in the running system tickets reach the kitchen over the network (C.5).

| Column     | Type          | Rules                                                        |
|------------|---------------|--------------------------------------------------------------|
| OrderID    | INT           | Primary key and FK to Orders, ON DELETE CASCADE (one-to-one) |
| CreatedAt  | DATETIME      | Not null, default GETDATE()                                  |
| TicketText | NVARCHAR(MAX) | Not null                                                     |

**AuditLog** - who did what and when.

| Column     | Type          | Rules                           |
|------------|---------------|---------------------------------|
| LogID      | INT IDENTITY  | Primary key                     |
| ActionText | NVARCHAR(200) | Not null                        |
| UserName   | NVARCHAR(50)  | Null (empty for system actions) |
| ActionDate | DATETIME      | Not null, default GETDATE()     |

#### C.4.2 Design decisions

- **Price history is kept.** OrderLines stores UnitPrice and ExtrasPrice at the moment of sale, so changing a menu price later never changes old orders or reports.

- **Totals are calculated, not stored.** Subtotal = sum of (UnitPrice + ExtrasPrice) x Qty; tax = 14% of the subtotal, rounded to 2 decimals. Storing only the lines means a total can never disagree with its items.

- **Void instead of delete.** A cashier voids an order (Status = 'Voided'), which removes it from revenue but keeps it on record and can be restored. Only the admin can delete; the cascade then removes its lines and ticket.

- **Integrity in the database.** Unique names, CHECK rules and foreign keys protect the data even if the program has a bug. An item that appears in old orders cannot be deleted; the admin marks it *not available* instead.

- **Audit trail.** Placing, voiding, restoring and deleting orders and changing prices each write an AuditLog row.

#### C.4.3 Data access (ADO.NET)

- **Parameterised queries everywhere** (@Name, @Price, ...) with explicit types and sizes, which prevents SQL injection.

- **Transactions.** Checkout inserts the Orders row (reading the new ID with OUTPUT INSERTED.OrderID), every OrderLines row and the audit row in one SqlTransaction; if any step fails, Rollback() leaves nothing half-saved. Void, restore and delete work the same way. The Audit log screen demonstrates Commit() and Rollback() live.

- **Connected and disconnected access.** SqlDataReader is used for fast reads (menu, login, order loading), and SqlDataAdapter + DataTable + BindingSource fill the grids.

- **Asynchronous queries** in Reports (OpenAsync, ExecuteScalarAsync, ExecuteReaderAsync) with a cancellation token.

- **Friendly errors.** Db.ShowError turns SQL error numbers into clear messages, for example 2627/2601 duplicate name, 547 a linked record or rule, 515 a missing value, 1205 deadlock, -2 timeout.

### C.5 Networking and Threads

The cashier POS and the kitchen communicate over **TCP** in a client-server model. The Kitchen Server (chef) listens on a port (default 5050) and any number of cashier POS clients connect to it, on the same PC (127.0.0.1) or across the local network. The server shows this PC's IPv4 addresses so cashiers on other PCs know where to connect.

<p align="center"><img src="docs/images/network-architecture.png" width="800" alt="Network architecture · clients, server and their threads"></p>

<p align="center"><em>Network architecture · clients, server and their threads</em></p>

Each POS saves the order to the database, then sends it to the kitchen; status updates come back on the same connection.

#### C.5.1 Protocol

Every message is a NetMessage object (Type, Sender, OrderNo, Text, Total, Time) serialised to JSON with System.Text.Json and encoded as UTF-8. Because TCP is a stream and does not keep message boundaries, each message is sent as a **frame**: a 4-byte big-endian length followed by the JSON body. The reader first reads exactly 4 bytes, then exactly that many bytes (ReadExactAsync loops until the full count arrives). Frames larger than 1,000,000 bytes or with a length of zero or less are rejected as invalid.

| Type        | Direction                  | Meaning                                                            |
|-------------|----------------------------|--------------------------------------------------------------------|
| HELLO       | Cashier to kitchen         | First message after connecting, carries the cashier name (user@PC) |
| ORDER       | Cashier to kitchen         | A new order: number, ticket text (items and extras), total         |
| ACK         | Kitchen to cashier         | Confirms a hello, an order or a message was received               |
| PREPARING   | Kitchen to cashier         | The chef started cooking the order                                 |
| READY       | Kitchen to cashier         | The order is ready to serve                                        |
| MSG         | Both ways                  | A free text message (kitchen broadcast or cashier note)            |
| PING / PONG | Kitchen to cashier / reply | Heartbeat every 15 seconds to keep the link checked                |
| SHUTDOWN    | Kitchen to all cashiers    | The server is stopping                                             |
| BYE         | Cashier to kitchen         | The cashier is disconnecting cleanly                               |
| ERROR       | Kitchen to cashier         | The request was invalid (for example an order with no items)       |

#### C.5.2 Life of an order

1.  The cashier presses **Checkout**. The order is saved in the database first, so a network problem can never lose a sale.

2.  KitchenLink.SendOrderAsync sends an ORDER frame. If the kitchen is offline, the order is put in a **pending queue** and the status bar shows how many are waiting.

3.  The server validates the order, adds a ticket card to the board, plays a sound, and replies with ACK.

4.  The chef presses **Start cooking**: the server sends PREPARING to the cashier who sent that order. **Mark READY** sends READY and removes the card. If that cashier has disconnected, the status is broadcast to all connected cashiers instead.

5.  The cashier's main window shows the news in gold with a sound, and the Kitchen link history records it.

6.  When the connection comes back, FlushPendingAsync sends every queued order in order.

#### C.5.3 Threads and asynchronous work

| Where                     | Mechanism                                                                             | Why                                                                                                     |
|---------------------------|---------------------------------------------------------------------------------------|---------------------------------------------------------------------------------------------------------|
| Server accept loop        | Task.Run(AcceptLoopAsync) with AcceptTcpClientAsync                                   | Waits for new cashiers without blocking the kitchen window                                              |
| One handler per cashier   | HandleClientAsync started for each connection                                         | Every cashier is read independently, so a slow one does not hold up the others                          |
| Server heartbeat          | A dedicated background Thread named *Kitchen heartbeat*                               | Wakes every 15 s (WaitHandle.WaitOne(15000)) to PING all cashiers and refresh the list                  |
| Client receive loop       | Task.Run(ReceiveLoopAsync)                                                            | Listens for kitchen messages all the time and answers PING with PONG                                    |
| Connect, send, disconnect | async / await                                                                         | The UI stays responsive; connecting times out after 5 s, a server send after 3 s, the goodbye after 2 s |
| Broadcast                 | Task.WhenAll                                                                          | Sends to all cashiers in parallel and counts how many received it                                       |
| Reports and CSV export    | async queries, Task.Run for the file write, IProgress\<int\>, CancellationTokenSource | Long work runs in the background with a live progress bar and a working **Cancel** button               |

#### C.5.4 Thread safety

- **Locks.** Shared lists (connected clients, pending orders, history) and counters are only touched inside lock (sync). The server copies the client list into a snapshot before looping over it, so a cashier joining or leaving during a broadcast cannot break the loop. Interlocked.Increment gives each client a unique ID.

- **One writer per stream.** Each connection has a SemaphoreSlim(1,1) write lock, so two frames (for example a PONG and an ORDER) can never interleave on the same socket. A second semaphore makes sure the pending queue is flushed by only one task at a time.

- **volatile flags** (connected, connecting, running) so every thread sees the current state.

- **UI thread only.** Controls may only be changed on the thread that created them. Network events arrive on background threads, so each form's UI() helper checks InvokeRequired and uses BeginInvoke to run the update on the UI thread, and skips it safely if the form was already closed. Progress\<int\> does the same for the report progress bar.

- **Clean shutdown.** A CancellationTokenSource stops all loops. Stopping the server sends SHUTDOWN to every cashier, stops the listener and closes every socket; logging out of the POS closes the client connection. Teardown closes the socket, stream and token exactly once, whichever thread notices the problem first.

#### C.5.5 Error handling and logging

Network errors are caught by type (SocketException, IOException, TimeoutException, ObjectDisposedException, JsonException, InvalidDataException), and each becomes a clear reason in the log, such as *The kitchen closed the connection* or *Network error: ...*. Port input is checked to be 1 to 65535, and a port already in use gets its own message. The server writes every event to the on-screen log and to kitchen-server.log next to the program.
