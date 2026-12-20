#Requires -Version 7.0

param(
    [Parameter(Mandatory)] [string] $RiderHome
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$rider = (Resolve-Path -LiteralPath $RiderHome).ProviderPath
$riderLib = Join-Path $rider 'lib'
if (!(Test-Path -LiteralPath $riderLib -PathType Container)) {
    throw "Expected Rider's lib directory under '$rider'."
}

$classpath = @("$riderLib/*")
foreach ($bundledPlugin in 'xml-plugin', 'css-plugin') {
    $pluginLib = Join-Path $rider "plugins/$bundledPlugin/lib"
    if (Test-Path -LiteralPath $pluginLib -PathType Container) {
        $classpath += "$pluginLib/*", "$pluginLib/modules/*"
    }
}

$output = Join-Path $PSScriptRoot 'build'
$stage = Join-Path $output ([guid]::NewGuid().ToString('N'))
$classes = Join-Path $stage 'classes'
$plugin = Join-Path $stage 'plugin/SLML/lib'
New-Item -ItemType Directory -Path $classes, $plugin | Out-Null

try {
    $sources = (Get-ChildItem (Join-Path $PSScriptRoot 'src/main/java') -Recurse -Filter '*.java' -File).FullName
    $resources = Join-Path $PSScriptRoot 'src/main/resources'
    javac --release 25 -encoding UTF-8 -classpath ($classpath -join [IO.Path]::PathSeparator) -d $classes @sources
    if ($LASTEXITCODE -ne 0) { throw 'Plugin compilation failed.' }

    jar --create --file (Join-Path $plugin 'slml.jar') -C $classes . -C $resources .
    if ($LASTEXITCODE -ne 0) { throw 'Plugin JAR creation failed.' }

    $archive = Join-Path $stage 'SLML.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $stage 'plugin'), $archive)
    $destination = Join-Path $output 'SLML.zip'
    Move-Item -LiteralPath $archive -Destination $destination -Force
    Write-Output $destination
} finally {
    # Remove only this invocation's staging directory inside build.
    $resolvedStage = (Resolve-Path -LiteralPath $stage).ProviderPath
    $resolvedOutput = (Resolve-Path -LiteralPath $output).ProviderPath
    if ([IO.Path]::GetDirectoryName($resolvedStage) -eq $resolvedOutput) {
        Remove-Item -LiteralPath $resolvedStage -Recurse -Force
    }
}
