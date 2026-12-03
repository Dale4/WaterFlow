param(
    [ValidateSet("dev", "test")]
    [string]$Env = "dev",

    [string]$Region = "us-west-1",

    [string]$ContainerName = "Api",

    [string]$EcrRepository = "waterflow/dataservices",

    [string]$ImageTag = "latest",

    [string]$SeedOperatorEmail,

    [string]$SeedOperatorPassword
)

$ErrorActionPreference = "Stop"

function ConvertTo-PlainObject {
    param($Value)

    if ($null -eq $Value) {
        return $null
    }

    if ($Value -is [string] -or $Value -is [bool] -or $Value -is [decimal] -or
        $Value -is [double] -or $Value -is [int] -or $Value -is [long] -or $Value -is [uint32]) {
        return $Value
    }

    if ($Value -is [datetime]) {
        return $Value.ToString("o")
    }

    if ($Value -is [System.Collections.IDictionary]) {
        $map = @{}
        foreach ($key in $Value.Keys) {
            $converted = ConvertTo-PlainObject $Value[$key]
            if ($null -ne $converted) {
                $map[$key] = $converted
            }
        }
        return $map
    }

    if ($Value -is [System.Collections.IEnumerable]) {
        $list = @()
        foreach ($item in $Value) {
            $list += ,(ConvertTo-PlainObject $item)
        }
        return ,$list
    }

    if ($Value -is [psobject]) {
        $map = @{}
        foreach ($property in $Value.PSObject.Properties) {
            $converted = ConvertTo-PlainObject $property.Value
            if ($null -ne $converted) {
                $map[$property.Name] = $converted
            }
        }
        return $map
    }

    return $Value
}

function ConvertTo-ArrayList {
    param($Value)

    if ($null -eq $Value) {
        return ,@()
    }

    if ($Value -is [string] -or $Value -isnot [System.Collections.IEnumerable]) {
        return ,@($Value)
    }

    $list = @()
    foreach ($item in $Value) {
        $list += ,$item
    }
    return ,$list
}

function ConvertTo-EcsJson {
    param($TaskDefinition)

    $plain = ConvertTo-PlainObject $TaskDefinition
    foreach ($name in @("containerDefinitions", "requiresCompatibilities", "volumes", "placementConstraints")) {
        if ($plain.ContainsKey($name) -and $plain[$name] -isnot [System.Collections.IList]) {
            $plain[$name] = ConvertTo-ArrayList $plain[$name]
        }
    }

    foreach ($container in @($plain["containerDefinitions"])) {
        if ($container -isnot [System.Collections.IDictionary]) {
            continue
        }
        foreach ($name in @("portMappings", "environment", "secrets", "mountPoints", "volumesFrom")) {
            if ($container.ContainsKey($name) -and $container[$name] -isnot [System.Collections.IList]) {
                $container[$name] = ConvertTo-ArrayList $container[$name]
            }
        }
    }

    return ($plain | ConvertTo-Json -Depth 30 -Compress)
}

function Read-DotEnvValue {
    param(
        [string]$Path,
        [string]$Name
    )

    if (-not (Test-Path -LiteralPath $Path)) {
        return $null
    }

    foreach ($line in Get-Content -LiteralPath $Path) {
        if ($line -match '^\s*([^#=]+)=(.*)$' -and $Matches[1].Trim() -eq $Name) {
            $raw = $Matches[2].Trim()
            if ($raw.Length -ge 2 -and $raw.StartsWith('"') -and $raw.EndsWith('"')) {
                return $raw.Substring(1, $raw.Length - 2)
            }
            return $raw
        }
    }

    return $null
}

function Set-ContainerEnvironment {
    param(
        $Container,
        [string]$Name,
        [string]$Value
    )

    $kept = @()
    foreach ($entry in @($Container.environment)) {
        if ($null -eq $entry -or $entry.name -eq $Name) {
            continue
        }
        $kept += $entry
    }
    $kept += [pscustomobject]@{ name = $Name; value = $Value }
    $Container | Add-Member -NotePropertyName environment -NotePropertyValue @($kept) -Force
}

function Get-AppPlatformStackName {
    param([string]$EnvName)

    $label = $EnvName.Substring(0, 1).ToUpperInvariant() + $EnvName.Substring(1)
    return "AppPlatform-$label-WaterFlow"
}

function Get-IamRoleName {
    param([string]$RoleArn)

    if ([string]::IsNullOrWhiteSpace($RoleArn)) {
        return $null
    }
    return $RoleArn.Split("/")[-1]
}

function Test-IamRoleExists {
    param([string]$RoleName)

    if ([string]::IsNullOrWhiteSpace($RoleName)) {
        return $false
    }

    aws iam get-role --role-name $RoleName --query "Role.Arn" --output text 2>$null | Out-Null
    return $LASTEXITCODE -eq 0
}

function Get-LiveExecutionRoleArn {
    param(
        [string]$StackName,
        [string]$Region
    )

    $names = aws cloudformation describe-stack-resources `
        --region $Region `
        --stack-name $StackName `
        --query "StackResources[?ResourceType=='AWS::IAM::Role'].PhysicalResourceId" `
        --output text
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($names) -or $names -eq "None") {
        return $null
    }

    $execution = @($names -split "\s+") | Where-Object { $_ -match "ExecutionRole" } | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($execution)) {
        return $null
    }

    $account = aws sts get-caller-identity --query Account --output text
    return "arn:aws:iam::${account}:role/$execution"
}

$dotenvPath = Join-Path (Split-Path $PSScriptRoot -Parent) "http\.env"
if ([string]::IsNullOrWhiteSpace($SeedOperatorEmail)) {
    $SeedOperatorEmail = Read-DotEnvValue -Path $dotenvPath -Name "AWS_OPERATOR_EMAIL"
}
if ([string]::IsNullOrWhiteSpace($SeedOperatorPassword)) {
    $SeedOperatorPassword = Read-DotEnvValue -Path $dotenvPath -Name "AWS_OPERATOR_PASSWORD"
}
if ([string]::IsNullOrWhiteSpace($SeedOperatorEmail) -or [string]::IsNullOrWhiteSpace($SeedOperatorPassword)) {
    throw "Seed operator email and password are required. Pass -SeedOperatorEmail and -SeedOperatorPassword, or set AWS_OPERATOR_EMAIL and AWS_OPERATOR_PASSWORD in http/.env."
}

$cluster = "app-platform-$Env"
$service = "app-platform-$Env-waterflow"

Write-Host "Deploying ${EcrRepository}:$ImageTag to $cluster / $service ($Region)"

$account = aws sts get-caller-identity --query Account --output text
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($account)) {
    throw "Could not read AWS account. Configure AWS CLI credentials first."
}

$image = "$account.dkr.ecr.$Region.amazonaws.com/${EcrRepository}:$ImageTag"
$stackName = Get-AppPlatformStackName -EnvName $Env
$missingEnv = "Service $service is not active on cluster $cluster. Recreate the stack first: from app-platform, .\scripts\deploy-env.ps1 -Env $Env -App WaterFlow"

$serviceJson = aws ecs describe-services `
    --region $Region `
    --cluster $cluster `
    --services $service `
    --output json | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) {
    throw $missingEnv
}

$ecsService = @($serviceJson.services) | Where-Object { $_.status -eq "ACTIVE" } | Select-Object -First 1
$taskDefArn = $ecsService.taskDefinition
if (-not $ecsService -or [string]::IsNullOrWhiteSpace($taskDefArn) -or $taskDefArn -eq "None") {
    throw $missingEnv
}

$td = aws ecs describe-task-definition `
    --region $Region `
    --task-definition $taskDefArn `
    --query taskDefinition `
    --output json | ConvertFrom-Json

$container = @($td.containerDefinitions) | Where-Object { $_.name -eq $ContainerName }
if (-not $container) {
    throw "Container '$ContainerName' was not found in $taskDefArn."
}

$container.image = $image
# The CDK service is registered on port 80 for nginx. The aspnet image cannot bind :80 as non-root.
$container | Add-Member -NotePropertyName user -NotePropertyValue "0" -Force
Set-ContainerEnvironment -Container $container -Name "Seed__OperatorEmail" -Value $SeedOperatorEmail
Set-ContainerEnvironment -Container $container -Name "Seed__OperatorPassword" -Value $SeedOperatorPassword
Write-Host "Setting Seed__OperatorEmail and Seed__OperatorPassword on the task"

foreach ($name in @(
        "taskDefinitionArn",
        "revision",
        "status",
        "requiresAttributes",
        "compatibilities",
        "registeredAt",
        "registeredBy",
        "deregisteredAt"
    )) {
    $td.PSObject.Properties.Remove($name)
}

$executionRoleArn = $td.executionRoleArn
$roleName = Get-IamRoleName $executionRoleArn
if (-not (Test-IamRoleExists $roleName)) {
    Write-Host "Task definition execution role $roleName is missing; using the live CloudFormation role"
    $liveRoleArn = Get-LiveExecutionRoleArn -StackName $stackName -Region $Region
    $liveRoleName = Get-IamRoleName $liveRoleArn
    if (-not (Test-IamRoleExists $liveRoleName)) {
        throw "Execution role for $service no longer exists. Recreate the stack first: from app-platform, .\scripts\deploy-env.ps1 -Env $Env -App WaterFlow"
    }
    $td | Add-Member -NotePropertyName executionRoleArn -NotePropertyValue $liveRoleArn -Force
    $roleName = $liveRoleName
}

if ($roleName) {
    Write-Host "Ensuring $roleName can pull from ECR"
    aws iam attach-role-policy `
        --role-name $roleName `
        --policy-arn "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to attach AmazonECSTaskExecutionRolePolicy to $roleName."
    }
}

$utf8 = New-Object System.Text.UTF8Encoding $false
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) "waterflow-task-def.json"
[System.IO.File]::WriteAllText($tmp, (ConvertTo-EcsJson $td), $utf8)

try {
    $newArn = aws ecs register-task-definition `
        --region $Region `
        --cli-input-json "file://$tmp" `
        --query "taskDefinition.taskDefinitionArn" `
        --output text
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($newArn)) {
        throw "Failed to register a new task definition."
    }
}
finally {
    Remove-Item -LiteralPath $tmp -ErrorAction SilentlyContinue
}

Write-Host "Registered $newArn"
Write-Host "Updating service to $image"

aws ecs update-service `
    --region $Region `
    --cluster $cluster `
    --service $service `
    --task-definition $newArn `
    --force-new-deployment `
    --query "service.{status:status,taskDefinition:taskDefinition}" `
    --output table
if ($LASTEXITCODE -ne 0) {
    throw "Failed to update service $service."
}

Write-Host "Waiting for service to stabilize..."
aws ecs wait services-stable --region $Region --cluster $cluster --services $service
if ($LASTEXITCODE -ne 0) {
    throw "Service $service did not become stable. Check ECS events and that $image exists."
}

Write-Host "Done. $service is running $image"
