param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or !$env:GH_TOKEN -or !$env:GITHUB_REPOSITORY) {
    throw 'Publishing requires a GitHub Actions job.'
}
if ($Tag -cnotmatch '\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z') {
    throw 'Expected a stable version tag.'
}
$manual = $env:GITHUB_EVENT_NAME -eq 'workflow_dispatch'
if ($manual) {
    if ($env:GITHUB_REF -cne 'refs/heads/main') { throw 'Manual releases must run on main.' }
} elseif ($env:GITHUB_EVENT_NAME -ne 'push' -or $env:GITHUB_REF -cne "refs/tags/$Tag") {
    throw 'Tag does not match the trigger.'
}
$sha = git rev-parse HEAD
if ($LASTEXITCODE -or $sha -ne $env:GITHUB_SHA) { throw 'Unexpected checkout.' }
$repo = $env:GITHUB_REPOSITORY
$api = "repos/$repo"
$files = @('Daymark.exe', "Daymark-$Tag-Windows.zip", 'SHA256SUMS.txt')
$assets = foreach ($name in $files) { Get-Item -LiteralPath (Join-Path $OutputDirectory $name) }
$notes = Join-Path $OutputDirectory 'NOTES.md'

function Invoke-GitHub {
    $result = & gh @args
    if ($LASTEXITCODE) { throw "GitHub CLI failed with code $LASTEXITCODE." }
    $result
}

function Assert-TagTarget {
    $refs = Invoke-GitHub api "$api/git/matching-refs/tags/$Tag" | ConvertFrom-Json
    $ref = $refs | Where-Object { $_.ref -ceq "refs/tags/$Tag" }
    if ($manual) {
        if ($ref) { throw "$Tag already exists. Use a new tag for a manual release." }
        return
    }
    if (!$ref) { throw 'The pushed tag no longer exists.' }
    $object = $ref.object
    if ($object.type -eq 'tag') {
        $annotated = Invoke-GitHub api "$api/git/tags/$($object.sha)" | ConvertFrom-Json
        $object = $annotated.object
    }
    if ($object.type -ne 'commit' -or $object.sha -ne $sha) { throw 'Tag target changed.' }
}

Assert-TagTarget
$version = [version]$Tag.Substring(1)
$releases = Invoke-GitHub api "$api/releases?per_page=100" --paginate --jq '.[] | [.tag_name, .draft, .prerelease] | @tsv'
foreach ($row in $releases) {
    $name, $draft, $pre = $row -split "`t"
    if ($name -eq $Tag) { throw "A release or draft for $Tag already exists. Check it before retrying." }
    if ($draft -eq 'false' -and $pre -eq 'false' -and $name -cmatch '^v[0-9]+\.[0-9]+\.[0-9]+$' -and
        [version]$name.Substring(1) -ge $version) { throw "$Tag must be newer than $name." }
}

# Keep incomplete uploads private. Never clobber an existing release or asset.
$options = @('--draft', '--repo', $repo, '--target', $sha, '--title', "Daymark $Tag", '--notes-file', $notes)
if (!$manual) { $options += '--verify-tag' }
$options += $assets.FullName
Invoke-GitHub release create $Tag @options
$id = Invoke-GitHub release view $Tag --repo $repo --json databaseId --jq '.databaseId'
if ($id -notmatch '^[0-9]+$') { throw 'Could not find the new draft.' }
$draft = Invoke-GitHub api "$api/releases/$id" | ConvertFrom-Json
if (!$draft.draft -or $draft.tag_name -cne $Tag -or $draft.target_commitish -ne $sha -or
    $draft.assets.Count -ne $files.Count) { throw 'Unexpected draft or incomplete uploads.' }
foreach ($local in $assets) {
    $remote = $draft.assets | Where-Object { $_.name -ceq $local.Name }
    $hash = (Get-FileHash -LiteralPath $local.FullName -Algorithm SHA256).Hash
    if ($remote.state -ne 'uploaded' -or $remote.size -ne $local.Length -or $remote.digest -ne "sha256:$hash") {
        throw "Could not verify $($local.Name). The release is still a draft."
    }
}
Assert-TagTarget
Invoke-GitHub api "$api/releases/$id" --method PATCH -F draft=false -f make_latest=true -f "target_commitish=$sha" --jq .html_url
