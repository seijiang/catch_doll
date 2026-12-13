# Unity MCP 调用桥
# 用途：不依赖 MCP 客户端集成，直接用 HTTP JSON-RPC 调用 Unity MCP 服务端。
# 这是本项目的「冻结探针」通道 —— 同一段调用可以逐轮重放并对比结果。
#
# 用法示例：
#   .\.tools\unity-mcp.ps1 -Action ping
#   .\.tools\unity-mcp.ps1 -Action instances
#   .\.tools\unity-mcp.ps1 -Action read -Uri "mcpforunity://editor/state"
#   .\.tools\unity-mcp.ps1 -Action call -Tool "read_console" -ArgsJson '{"action":"get","types":["error"],"count":20}'
#
# 注意：本文件由 Windows PowerShell 5.1 执行，必须保存为「带 BOM 的 UTF-8」，
# 否则中文注释会被按 GBK 误读并破坏语法。

param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('ping', 'tools', 'resources', 'read', 'call', 'instances')]
    [string]$Action,

    [string]$Tool,
    [string]$Uri,
    [string]$ArgsJson = '{}',
    [string]$McpUrl = 'http://127.0.0.1:8080/mcp',
    [switch]$Raw
)

$ErrorActionPreference = 'Stop'

function Send-Rpc {
    param([string]$Body, [string]$SessionId)
    $headers = @{ 'Accept' = 'application/json, text/event-stream' }
    if ($SessionId) { $headers['mcp-session-id'] = $SessionId }
    # PS 5.1 会把字符串 body 按 ASCII 编码发出去，中文会变成 '?'。必须显式传 UTF-8 字节。
    $bodyBytes = [System.Text.Encoding]::UTF8.GetBytes($Body)
    $resp = Invoke-WebRequest -Uri $McpUrl -Method Post -Body $bodyBytes -ContentType 'application/json; charset=utf-8' `
        -Headers $headers -TimeoutSec 300 -UseBasicParsing
    $sid = $null
    try { $sid = $resp.Headers['mcp-session-id'] } catch { }
    if ($sid -is [array]) { $sid = $sid[0] }

    # PS 5.1 在响应头没有 charset 时按 ISO-8859-1 解码，会把中文弄成乱码。
    # 统一改成从原始字节按 UTF-8 解。
    $content = $resp.Content
    try { 
        if ($resp.RawContentStream) { 
            $bytes = $resp.RawContentStream.ToArray()
            if ($bytes -and $bytes.Length -gt 0) { $content = [System.Text.Encoding]::UTF8.GetString($bytes) }
        }
    } catch { }
    return @{ Content = $content; Session = $sid }
}
# SSE 流里会夹着若干 notifications/message 事件，必须按 id 精确挑出真正的响应。
function Select-McpResponse {
    param([string]$Content, [int]$Id)
    foreach ($line in ($Content -split "`r?`n")) {
        if (-not $line.StartsWith('data: ')) { continue }
        $json = $line.Substring(6).Trim()
        if (-not $json.StartsWith('{')) { continue }
        try { $obj = $json | ConvertFrom-Json } catch { continue }
        if ($null -ne $obj.id -and [int]$obj.id -eq $Id) { return $json }
    }
    return ''
}

# ---------- 建立会话 ----------
$initBody = @{
    jsonrpc = '2.0'; id = 1; method = 'initialize'
    params  = @{ protocolVersion = '2024-11-05'; capabilities = @{}; clientInfo = @{ name = 'dsh-unity-bridge'; version = '1.0' } }
} | ConvertTo-Json -Depth 8 -Compress
$init = Send-Rpc -Body $initBody
$session = $init.Session
if (-not $session) { throw "握手失败：未取得 mcp-session-id" }

$noteBody = @{ jsonrpc = '2.0'; method = 'notifications/initialized' } | ConvertTo-Json -Compress
[void](Send-Rpc -Body $noteBody -SessionId $session)

function Invoke-McpMethod {
    param([string]$Method, $Params, [int]$Id = 2)
    $body = @{ jsonrpc = '2.0'; id = $Id; method = $Method; params = $Params } | ConvertTo-Json -Depth 12 -Compress
    $r = Send-Rpc -Body $body -SessionId $session
    $json = Select-McpResponse -Content $r.Content -Id $Id
    if (-not $json) { throw "未取到 id=$Id 的响应。原始内容：`n$($r.Content)" }
    return ($json | ConvertFrom-Json)
}

switch ($Action) {
    'ping' {
        $obj = Invoke-McpMethod -Method 'tools/list' -Params @{}
        $names = @($obj.result.tools | ForEach-Object { $_.name })
        Write-Output "MCP 服务端在线 OK  工具数: $($names.Count)"
        if ($names.Count -gt 0) { Write-Output ($names -join ', ') }
    }
    'tools' {
        $obj = Invoke-McpMethod -Method 'tools/list' -Params @{}
        if ($Raw) { $obj | ConvertTo-Json -Depth 30 } else { $obj.result.tools | ConvertTo-Json -Depth 10 }
    }
    'resources' {
        $obj = Invoke-McpMethod -Method 'resources/list' -Params @{}
        if ($Raw) { $obj | ConvertTo-Json -Depth 30 } else { $obj.result.resources | ConvertTo-Json -Depth 10 }
    }
    'read' {
        if (-not $Uri) { throw '-Action read 需要 -Uri' }
        $obj = Invoke-McpMethod -Method 'resources/read' -Params @{ uri = $Uri }
        if ($Raw) { $obj | ConvertTo-Json -Depth 30 } else { $obj.result.contents[0].text }
    }
    'instances' {
        $obj = Invoke-McpMethod -Method 'resources/read' -Params @{ uri = 'mcpforunity://instances' }
        if ($Raw) { $obj | ConvertTo-Json -Depth 30 } else { $obj.result.contents[0].text }
    }
    'call' {
        if (-not $Tool) { throw '-Action call 需要 -Tool' }
        $arguments = @{}
        if ($ArgsJson -and $ArgsJson -ne '{}') {
            $arguments = ($ArgsJson | ConvertFrom-Json)
        }
        $obj = Invoke-McpMethod -Method 'tools/call' -Params @{ name = $Tool; arguments = $arguments }
        if ($Raw) { $obj | ConvertTo-Json -Depth 40 } else { $obj.result | ConvertTo-Json -Depth 40 }
    }
}