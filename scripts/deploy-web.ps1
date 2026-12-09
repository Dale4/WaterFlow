param(
    [ValidateSet("dev", "test")]
    [string]$Env = "dev",

    [string]$Region = "us-west-1",

    [string]$ApiBaseUrl = "/waterflow"
)

$ErrorActionPreference = "Stop"

function Get-AppPlatformStackName {
    param([string]$EnvName)

    $label = $EnvName.Substring(0, 1).ToUpperInvariant() + $EnvName.Substring(1)
    return "AppPlatform-$label-WaterFlow"
}

function Get-StackOutput {
    param(
        [string]$StackName,
        [string]$RegionName,
        [string]$Key
    )

    $value = aws cloudformation describe-stacks `
        --region $RegionName `
        --stack-name $StackName `
        --query "Stacks[0].Outputs[?OutputKey=='$Key'].OutputValue | [0]" `
        --output text
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($value) -or $value -eq "None") {
        throw "Stack $StackName has no output $Key."
    }

    return $value.Trim()
}

$root = Split-Path $PSScriptRoot -Parent
$stackName = Get-AppPlatformStackName -EnvName $Env
$bucket = Get-StackOutput -StackName $stackName -RegionName $Region -Key "FrontendBucket"
$distributionId = Get-StackOutput -StackName $stackName -RegionName $Region -Key "FrontendDistributionId"
$siteUrl = Get-StackOutput -StackName $stackName -RegionName $Region -Key "FrontendUrl"

Write-Host "Building web for $siteUrl with VITE_API_BASE_URL=$ApiBaseUrl"
$env:VITE_API_BASE_URL = $ApiBaseUrl
npm run build --prefix (Join-Path $root "web")
if ($LASTEXITCODE -ne 0) {
    throw "npm run build failed."
}

$dist = Join-Path $root "web\dist"
if (-not (Test-Path -LiteralPath (Join-Path $dist "index.html"))) {
    throw "web/dist/index.html was not produced."
}

Write-Host "Uploading $dist to s3://$bucket"
aws s3 sync $dist "s3://$bucket" --delete --region $Region
if ($LASTEXITCODE -ne 0) {
    throw "s3 sync failed."
}

Write-Host "Invalidating CloudFront $distributionId"
$invalidationId = aws cloudfront create-invalidation `
    --distribution-id $distributionId `
    --paths "/*" `
    --query "Invalidation.Id" `
    --output text
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($invalidationId) -or $invalidationId -eq "None") {
    throw "CloudFront invalidation failed."
}

Write-Host "Invalidation $invalidationId started. Site: $siteUrl"
