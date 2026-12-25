# Tasks from Jira - reloaded

A plugin for [ManicTime](https://www.manictime.com) that imports Jira tasks as tags and saves tagged time to Jira as worklogs. It is an independent plugin, not made by ManicTime.

The plugin is under development. The repository holds the build and test setup and no working function.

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

## Code style

The code follows the [C# at Google Style Guide](https://google.github.io/styleguide/csharpguide.html) with a column limit of 120. The rules are in `.editorconfig`, and the build fails when the code breaks one. This command fixes most violations:

```powershell
dotnet format
```
