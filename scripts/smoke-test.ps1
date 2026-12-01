<#
.SYNOPSIS
    Smoke test: the happy path of an order against the RUNNING system, through the gateway (by default the docker compose one, port 5000).

.DESCRIPTION
    Not a replacement for the test suite: a quick end-to-end check that a deployed system starts and its main
    flow works. Waits for /health/ready, then: menu (Menu service) -> create order -> add item -> discount -> confirm ->
    start preparation -> mark ready -> deliver, checking every response. Exits with code 1 on the first failure.

.EXAMPLE
    docker compose --profile app up -d --build
    ./scripts/smoke-test.ps1
    ./scripts/smoke-test.ps1 -BaseUrl http://localhost:5102 -MenuUrl http://localhost:5103 -TimeoutSeconds 120   # straight to the services
#>
param(
    [string] $BaseUrl = "http://localhost:5000",
    [string] $MenuUrl = "http://localhost:5000",
    [int] $TimeoutSeconds = 90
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

function Assert([bool] $condition, [string] $message) {
    if (-not $condition) { throw $message }
}

Write-Host "Smoke test against $BaseUrl"

Step "API ready (/health/ready)" {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ($true) {
        try { Invoke-WebRequest "$BaseUrl/health/ready" -UseBasicParsing -TimeoutSec 5 | Out-Null; break }
        catch { if ((Get-Date) -gt $deadline) { throw "not ready after $TimeoutSeconds s" }; Start-Sleep -Seconds 2 }
    }
}

$menu = Step "menu (Menu service) has orderable items" {
    $items = @(Invoke-RestMethod "$MenuUrl/api/menu")
    Assert ($items.Count -gt 0) "the menu is empty"
    $items
}
$dish = $menu | Where-Object { $_.canBeOrdered } | Select-Object -First 1

$orderId = Step "create order (201)" {
    $created = Invoke-WebRequest "$BaseUrl/api/orders" -Method Post -ContentType "application/json" -Body '{"tableNumber":99}' -UseBasicParsing
    Assert ($created.StatusCode -eq 201) "expected 201, got $($created.StatusCode)"
    ($created.Content | ConvertFrom-Json).id
}
$orderUrl = "$BaseUrl/api/orders/$orderId"

Step "add 2 x '$($dish.name)' (once Orders' catalog has it)" {
    # Eventual consistency: Orders learns menu items through Menu's events, a moment after Menu shows them.
    # Until then Orders answers 404 for the item; retry for a while instead of failing at once.
    $body = @{ menuItemId = $dish.id; quantity = 2 } | ConvertTo-Json
    $deadline = (Get-Date).AddSeconds(30)
    while ($true) {
        try { Invoke-RestMethod "$orderUrl/items" -Method Post -ContentType "application/json" -Body $body | Out-Null; break }
        catch {
            $notYet = $_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 404
            if (-not $notYet -or (Get-Date) -gt $deadline) { throw }
            Start-Sleep -Seconds 1
        }
    }
}

Step "apply best discount (manual 10% competes)" {
    Invoke-RestMethod "$orderUrl/discount" -Method Post -ContentType "application/json" -Body '{"manualPercentage":10}' | Out-Null
}

Step "order totals are consistent" {
    $order = Invoke-RestMethod $orderUrl
    Assert ($order.subtotal -gt 0) "subtotal is 0"
    Assert ($order.discountAmount -gt 0) "no discount applied"
    Assert ([decimal]$order.total -eq ([decimal]$order.subtotal - [decimal]$order.discountAmount)) "total != subtotal - discount"
}

foreach ($transition in @(
        @{ Action = "confirm"; Status = "Confirmed" },
        @{ Action = "start-preparation"; Status = "InPreparation" },
        @{ Action = "mark-ready"; Status = "Ready" },
        @{ Action = "deliver"; Status = "Delivered" })) {
    Step "$($transition.Action) -> $($transition.Status)" {
        Invoke-RestMethod "$orderUrl/$($transition.Action)" -Method Post | Out-Null
        $status = (Invoke-RestMethod $orderUrl).status
        Assert ($status -eq $transition.Status) "status is $status"
    }
}

Step "invalid transition is rejected with 409 ProblemDetails" {
    try {
        Invoke-WebRequest "$orderUrl/cancel" -Method Post -UseBasicParsing | Out-Null
        throw "cancelling a delivered order was accepted"
    }
    catch [System.Net.WebException] {
        $response = $_.Exception.Response
        Assert ([int]$response.StatusCode -eq 409) "expected 409, got $([int]$response.StatusCode)"
        Assert ($response.ContentType -like "application/problem+json*") "expected ProblemDetails, got $($response.ContentType)"
    }
}

Write-Host "Smoke test passed: order $orderId went from Created to Delivered." -ForegroundColor Green
