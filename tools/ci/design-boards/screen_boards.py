"""Curated screen -> board map with explicit provenance (C-PLAT, M-017).

Why a table instead of a guess
------------------------------
The first version of the manifest tried to derive this automatically and it mis-bound real
screens: ``ProductsPage`` (title "کالاها") did not match its board ("فهرست کالاها"), while
``InvoiceDetailsPage`` (title "فاکتور") matched the *customer* board ``Customer-Invoice-Detail``
by accident. A fuzzy matcher that is silently wrong is worse than an explicit list that can be
checked, so the mapping is a table and every row says where it comes from.

Provenance values
-----------------
``fidelity-test``  The xunit test that gates that screen lists this board next to it. This is
                   the strongest kind: CI evidence and the fidelity gate agree by construction.
``canvas-title``   The page Title equals the board title in ``docs/design/canvas.json``.
``board-index``    ``docs/design/README.md`` names the board for this screen and no test/canvas
                   signal exists. Weaker: recorded here so it can be challenged, not hidden.

A screen with no row is NOT approximated onto a nearby board. It appears in the manifest with
``board_mapped: false`` and its reason, so the gap is countable.
"""

from __future__ import annotations

# screen xaml file -> (boards, provenance, reason)
SCREEN_BOARDS: dict[str, tuple[list[str], str, str]] = {
    # --- asserted by tests/Kandoo.App.Tests/CWinBDesktopBoardFidelityTests.cs -------------
    "ProductsPage.xaml": (["Products.dc.html"], "fidelity-test", "CWinBDesktopBoardFidelityTests"),
    "ProductEditorPage.xaml": (
        ["Product.dc.html", "Product-Edit.dc.html"],
        "fidelity-test",
        "CWinBDesktopBoardFidelityTests (create + edit share the editor page)",
    ),
    "CustomersPage.xaml": (["Customers.dc.html"], "fidelity-test", "CWinBDesktopBoardFidelityTests"),
    "ReceivablesPage.xaml": (["Receivables.dc.html"], "fidelity-test", "CWinBDesktopBoardFidelityTests"),
    "ReturnsPage.xaml": (["Return.dc.html"], "fidelity-test", "CWinBDesktopBoardFidelityTests"),
    "SettingsPage.xaml": (["Settings.dc.html"], "fidelity-test", "CWinBDesktopBoardFidelityTests"),
    "DevicesPage.xaml": (["Devices.dc.html"], "fidelity-test", "CWinBDesktopBoardFidelityTests"),
    "AccountingPage.xaml": (
        ["Accounting.dc.html", "Sales-Report.dc.html", "Inventory-Value.dc.html", "Pro-View.dc.html"],
        "fidelity-test",
        "CWinBDesktopBoardFidelityTests (one page renders four accounting views)",
    ),
    "StatesPage.xaml": (["States.dc.html"], "fidelity-test", "CWinBDesktopBoardFidelityTests"),
    # --- PO 2026-12-01 §4: MainPage IS the store workspace (Review.dc.html) --------------
    "MainPage.xaml": (
        ["Review.dc.html"],
        "fidelity-test",
        "MainPageWorkspaceBoardTextTests (store workspace per PO executive order 2026-12-01 §4)",
    ),
    # --- page Title equals the board title in canvas.json --------------------------------
    "SetupWizardPage.xaml": (["Setup.dc.html"], "canvas-title", "both titled راه‌اندازی اولیه"),
    "ReviewQueuePage.xaml": (["Review.dc.html"], "canvas-title", "both titled صف بازبینی"),
    "RoleSelectionPage.xaml": (
        ["Role-Select-v2.dc.html"],
        "canvas-title",
        "both titled انتخاب نقش (v2 is the approved style)",
    ),
    "PhonePairPage.xaml": (
        ["Phone-Pair.dc.html"],
        "canvas-title",
        "Android typed pairing screen per M-047 Task 3",
    ),
    # --- README board index; no test asserts the pair yet --------------------------------
    "CreateInvoicePage.xaml": (
        ["Invoice.dc.html"],
        "board-index",
        "README: `Invoice` = invoice issue; no fidelity test binds this page yet",
    ),
    "InvoicesListPage.xaml": (
        ["Invoices.dc.html"],
        "board-index",
        "README: `Invoices` = invoices list; no fidelity test binds this page yet",
    ),
    # --- customer screens: boards exist, pages are shipped, pair by README --------------
    "CustomerInvoicesPage.xaml": (
        ["Customer-Invoices-v2.dc.html"],
        "board-index",
        "README page 1: `Customer-Invoices-v2` = my invoices (customer)",
    ),
    "CustomerInvoiceDetailPage.xaml": (
        ["Customer-Invoice-Detail.dc.html"],
        "board-index",
        "README page 4: `Customer-Invoice-Detail`",
    ),
}

# Screens that are deliberately NOT mapped to a board, with the reason. Listing them keeps
# "every shipped screen" falsifiable: they are reported, not dropped.
NON_BOARD_SCREENS: dict[str, str] = {
    "CrashReportPage.xaml": "diagnostic surface reachable from any error page; no approved board",
    "CustomerOtpPage.xaml": "OTP entry inside the customer login flow; no board of its own",
    "InvoiceDetailsPage.xaml": "store-side invoice drill-in; the customer board does not apply",
}
