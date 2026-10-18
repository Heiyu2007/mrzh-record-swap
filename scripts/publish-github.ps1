# 把本项目发布到 GitHub（纯 REST API，不需要本机装 git / gh）
#
# 用法：
#   $env:GITHUB_TOKEN = 'xxx'
#   .\scripts\publish-github.ps1                      # 新建仓库并推送
#   .\scripts\publish-github.ps1 -Repo 已有仓库名       # 已存在但为空的仓库也能推
#
# 特点：
#   * 仓库是空仓库时，先用 Contents API 放个占位文件初始化，再建一个**无父提交**的根 commit，
#     最后 force 指向 main —— 分支上只留一个 commit，日期就是我们指定的那天。
#   * 已存在且非空的仓库直接报错，不覆盖。
param(
    [string]$Token = $env:GITHUB_TOKEN,
    [string]$Repo = 'mrzh-record-swap',
    [string]$Owner = '',
    [string]$Description = '明日助手 —— 把游戏录出来的录像，在文件名出现的瞬间换成自己的照片 / 视频（相册名片）',
    [string]$CommitMessage = 'Initial commit',
    [string]$CommitDate = '2026-10-18T20:15:00+08:00',
    [string]$CommitName = '许灵',
    [string]$CommitEmail = '',
    [switch]$Private
)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

if ([string]::IsNullOrWhiteSpace($Token)) { throw "缺少 Token：设置 `$env:GITHUB_TOKEN 或传 -Token" }

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$H = @{
    Authorization = "token $Token"
    'User-Agent'  = 'mrzh-record-swap-publisher'
    Accept        = 'application/vnd.github+json'
}

function Api([string]$Method, [string]$Path, $Body, [int]$Retry = 3) {
    for ($i = 0; $i -lt $Retry; $i++) {
        try {
            $req = @{ Method = $Method; Uri = "https://api.github.com$Path"; Headers = $H; UseBasicParsing = $true }
            if ($null -ne $Body) {
                $req.Body = [System.Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 20 -Compress))
                $req.ContentType = 'application/json; charset=utf-8'
            }
            return Invoke-RestMethod @req
        } catch {
            $msg = $_.Exception.Message
            if ($_.ErrorDetails) { $msg += " | " + $_.ErrorDetails.Message }
            if ($i -eq $Retry - 1) { throw $msg }
            Start-Sleep -Seconds (2 + $i * 2)
        }
    }
}

Write-Host "[1/7] 校验 Token" -ForegroundColor Cyan
$me = Api 'GET' '/user' $null
if ([string]::IsNullOrWhiteSpace($Owner)) { $Owner = $me.login }
$slug = "$Owner/$Repo"
Write-Host "      账号：$($me.login)　目标仓库：$slug"

Write-Host "[2/7] 检查仓库" -ForegroundColor Cyan
$repoInfo = $null
try { $repoInfo = Api 'GET' "/repos/$slug" $null } catch { }
if (-not $repoInfo) {
    $repoInfo = Api 'POST' '/user/repos' @{
        name        = $Repo
        description = $Description
        private     = [bool]$Private
        has_issues  = $true
        has_wiki    = $false
        auto_init   = $false
    }
    Write-Host "      已创建：$($repoInfo.html_url)"
} else {
    Write-Host "      已存在：$($repoInfo.html_url)"
}

$head = $null
try { $head = Api 'GET' "/repos/$slug/git/ref/heads/main" $null } catch { }
if ($head) {
    throw "仓库 main 分支已有内容（$($head.object.sha.Substring(0,8))），本脚本不覆盖，请换仓库名"
}

Write-Host "[3/7] 初始化空仓库（Contents 占位，稍后被根提交覆盖）" -ForegroundColor Cyan
Api 'PUT' "/repos/$slug/contents/.init" @{
    message = 'init'
    content = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("temp`n"))
    branch  = 'main'
} | Out-Null
Start-Sleep -Seconds 2

Write-Host "[4/7] 上传文件（blob）" -ForegroundColor Cyan
$skip = @('\\src\\MingRiHelper\.cs\.bak$', '\\last-run\.log$', '\\\.git\\', '\\_test\d*\\', '\\tools\\ffmpeg\.exe$', '\\config\.ini$')
$files = Get-ChildItem -Path $root -Recurse -File | Where-Object {
    $rel = $_.FullName.Substring($root.Length).TrimStart('\')
    foreach ($s in $skip) { if ($rel -match $s) { return $false } }
    $true
}
$tree = New-Object System.Collections.ArrayList
foreach ($f in $files) {
    $rel = $f.FullName.Substring($root.Length).TrimStart('\').Replace('\', '/')
    $b64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($f.FullName))
    $blob = Api 'POST' "/repos/$slug/git/blobs" @{ content = $b64; encoding = 'base64' }
    [void]$tree.Add(@{ path = $rel; mode = '100644'; type = 'blob'; sha = $blob.sha })
    Write-Host ("      {0,-34} {1,9:N0} B  {2}" -f $rel, $f.Length, $blob.sha.Substring(0, 8))
}

Write-Host "[5/7] 建 tree" -ForegroundColor Cyan
$treeInfo = Api 'POST' "/repos/$slug/git/trees" @{ tree = $tree.ToArray() }
if ([string]::IsNullOrEmpty($CommitEmail)) { $CommitEmail = "$($me.login)@users.noreply.github.com" }

Write-Host "[6/7] 建根提交（无父提交，时间 $CommitDate）" -ForegroundColor Cyan
$commit = Api 'POST' "/repos/$slug/git/commits" @{
    message   = $CommitMessage
    tree      = $treeInfo.sha
    author    = @{ name = $CommitName; email = $CommitEmail; date = $CommitDate }
    committer = @{ name = $CommitName; email = $CommitEmail; date = $CommitDate }
}
Write-Host "      commit：$($commit.sha)"

Write-Host "[7/7] 强制指向 main" -ForegroundColor Cyan
Api 'PATCH' "/repos/$slug/git/refs/heads/main" @{ sha = $commit.sha; force = $true } | Out-Null
Api 'PATCH' "/repos/$slug" @{ default_branch = 'main' } | Out-Null

$final = Api 'GET' "/repos/$slug" $null
Write-Host ""
Write-Host "完成：$($final.html_url)" -ForegroundColor Green
Write-Host "提交：$($final.html_url)/commit/$($commit.sha)"
Write-Host "作者：$CommitName <$CommitEmail>　提交时间：$CommitDate"
