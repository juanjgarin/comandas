<#
.SYNOPSIS
    End-to-end walkthrough: waiter -> kitchen -> ready -> notification, against the RUNNING system in containers.

.DESCRIPTION
    Goes through the frontend's own address (nginx on port 3000, which forwards to the gateway), like the browser:
    a waiter confirms an order, the kitchen ticket appears and is started and finished, the order follows to Ready
    and is delivered, and the notifications worker logs the "email". The one step that needs Docker is reading that
    log; without it (or with -SkipNotificationCheck) the rest still runs. Exit code 1 on the first failure.

.EXAMPLE
    docker compose --profile app up -d --build --wait
    ./scripts/walkthrough.ps1
#>
param(
    [string] $BaseUrl = "http://localhost:3000",
    [int] $Table = 90,
    [int] $TimeoutSeconds = 30,
    [switch] $SkipNotificationCheck
)

$ErrorActionPreference = "Stop"

function Step([string] $name, [scriptblock] $action) {
    try {
        $result = & $action
        Write-Host "  ok   $name"
        return $result
    }
    catch {
        Write-Host "  FAIL $name -> $($_.Exception.Message)" -ForegroundColor Red
        exit 1
    }
}

# Waits until the condition returns a value (eventual consistency: the services talk through events).
function WaitFor([string] $what, [scriptblock] $condition) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $value = & $condition
        if ($value) { return $value }
        Start-Sleep -Milliseconds 300
    }
    throw "Timed out waiting for: $what"
}

$json = "application/json"

Step "frontend is served" { if ((Invoke-WebRequest "$BaseUrl/waiter" -UseBasicParsing).Content -notmatch "<div id=`"root`">") { throw "not the app" } } | Out-Null
$dish = Step "menu has a dish to order" { (Invoke-RestMethod "$BaseUrl/api/menu") | Where-Object { $_.kind -eq "Dish" -and $_.canBeOrdered } | Select-Object -First 1 }
$orderId = Step "waiter opens table $Table" { (Invoke-RestMethod "$BaseUrl/api/orders" -Method Post -ContentType $json -Body (@{ tableNumber = $Table } | ConvertTo-Json)).id }
Step "waiter adds 2x $($dish.name)" { Invoke-RestMethod "$BaseUrl/api/orders/$orderId/items" -Method Post -ContentType $json -Body (@{ menuItemId = $dish.id; quantity = 2 } | ConvertTo-Json) | Out-Null }
Step "waiter confirms" { Invoke-RestMethod "$BaseUrl/api/orders/$orderId/confirm" -Method Post | Out-Null }

$ticket = Step "kitchen ticket appears (OrderConfirmed -> Kitchen)" {
    WaitFor "a ticket for the order" { (Invoke-RestMethod "$BaseUrl/api/kitchen/tickets") | Where-Object { $_.orderId -eq $orderId } }
}
Step "kitchen starts it" { Invoke-RestMethod "$BaseUrl/api/kitchen/tickets/$($ticket.id)/start" -Method Post | Out-Null }
Step "order becomes InPreparation (OrderPreparationStarted -> Orders)" {
    WaitFor "InPreparation" { (Invoke-RestMethod "$BaseUrl/api/orders/$orderId").status -eq "InPreparation" } | Out-Null
}
Step "kitchen marks it ready" { Invoke-RestMethod "$BaseUrl/api/kitchen/tickets/$($ticket.id)/ready" -Method Post | Out-Null }
Step "order becomes Ready (OrderReady -> Orders)" {
    WaitFor "Ready" { (Invoke-RestMethod "$BaseUrl/api/orders/$orderId").status -eq "Ready" } | Out-Null
}

if (-not $SkipNotificationCheck) {
    Step "notifications worker logs the email (OrderReady -> Notifications)" {
        WaitFor "the email log line" { (docker compose logs notifications-worker --tail 200 2>&1 | Out-String) -match [regex]::Escape($orderId) } | Out-Null
    }
}

Step "waiter delivers" { Invoke-RestMethod "$BaseUrl/api/orders/$orderId/deliver" -Method Post | Out-Null }
Step "order ends Delivered" { if ((Invoke-RestMethod "$BaseUrl/api/orders/$orderId").status -ne "Delivered") { throw "wrong status" } }

Write-Host "Walkthrough passed: order $orderId went from the waiter to the kitchen, to ready, to a notification, to delivered."
