# Tasks from Jira - reloaded

A plugin for [ManicTime](https://www.manictime.com) that imports Jira tasks as tags and saves tagged time to Jira as worklogs. It is an independent plugin, not made by ManicTime.

The plugin is under development. It works with Jira Cloud:

- It signs you in to Jira in the browser and imports the tasks of the projects and statuses that you choose.
- It saves the tag entries of a range of days as worklogs. After a save, your worklogs in Jira match your tag entries for these days. The plugin deletes a worklog of yours that has no tag entry in the range, so edit your time in ManicTime and not in Jira.

## Differences from the original plugin

The plugin fixes faults of ManicTime's own Jira plugin, "Issues from Jira", and adds features to it. [new-features-fixes.md](new-features-fixes.md) lists every difference, by area of the plugin and by severity.

Start with the entries under "Major". They cover the worklogs that the original duplicates or leaves behind in Jira, the cancel of a running save, and the security of the sign-in.

Features from original that are missing here: Jira Server and Data Center, Tempo, the rounding of durations, and the grouping of tag entries.

## Build

The build needs:

- Windows
- The .NET SDK 11.0
- An installed ManicTime. The plugin compiles against assemblies of ManicTime, and the repository does not contain them.

Run in the repository root:

```powershell
dotnet build
```

The build writes the plugin package, the folder that ManicTime loads a plugin from, to `artifacts\package\DenisB.TagSource.Jira`.

The build looks for ManicTime in `%ProgramFiles%\ManicTime`. When ManicTime is installed in another folder, name the folder in the build setting `ManicTimeDir`:

```powershell
dotnet build -p:ManicTimeDir="D:\Apps\ManicTime"
```

## Tests

The build runs the automated tests and fails when a test fails. The tests need no Jira account and no running ManicTime.

A test that implements a case of the test plans carries the id of the case. This command runs the tests of one case:

```powershell
dotnet build -p:TestCase=T5.5-3
```

This command builds without running the tests:

```powershell
dotnet build -p:RunTests=false
```

### Live tests

A second suite runs the plugin against a live Jira site. The build compiles it and does not run it. It needs a Jira Cloud site with more than 100 tasks, and a project in which it can create and delete tasks. It works only on tasks that it creates.

1. Copy `live-tests.example.json` to `live-tests.local.json`. Git ignores the copy, because it will hold your tokens.
2. Fill in `cloudId`, `siteUrl` and `projectKey`. `https://<your site>.atlassian.net/_edge/tenant_info` shows the cloud id of a site.
3. Run in the repository root:

   ```powershell
   dotnet run --project tests\DenisB.TagPlugins.Jira.LiveTests
   ```

The first run opens the browser for the sign-in. The sign-in app of the plugin is not shared yet, so only its owner can approve it. The suite stores the tokens in `live-tests.local.json`, and later runs need no browser.

## Code style

The code follows the [C# at Google Style Guide](https://google.github.io/styleguide/csharpguide.html) with a column limit of 120. The rules are in `.editorconfig`, and the build fails when the code breaks one. This command fixes most violations:

```powershell
dotnet format
```
