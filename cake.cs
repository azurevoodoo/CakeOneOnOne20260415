#:sdk Cake.Sdk@6.1.1

var target = Argument("target", "Pack");

Setup(context =>
{
    var buildDate = DateTimeOffset.UtcNow;
    var configuration = Argument("configuration", "Release");
    var version = FormattableString.Invariant($"{buildDate.Year}.{buildDate.Month}.{buildDate.Day}.{buildDate.Hour}");
    var msbuildsettings = new DotNetMSBuildSettings()
                            .SetVersion(version)
                            .SetConfiguration(configuration);
    return new BuildData(
        Configuration: configuration,
        Version: version,
        MSBuildSettings: msbuildsettings,
        ArtifactsDirectory: MakeAbsolute(new DirectoryPath("./artifacts")),
        SolutionFile: MakeAbsolute(new FilePath("./src/Example.slnx"))
    );
});

//////////////////////////////////////////////////////////////////////
// TASKS
//////////////////////////////////////////////////////////////////////

Task("Clean")
    .Does<BuildData>((context, data) =>
{
    CleanDirectory($"./src/Example/bin/{data.Configuration}");
    CleanDirectory(data.ArtifactsDirectory);
});

Task("Restore")
    .IsDependentOn("Clean")
    .Does<BuildData>((context, data) =>
{
    DotNetRestore(data.SolutionFile.FullPath, new DotNetRestoreSettings
    {
        MSBuildSettings = data.MSBuildSettings
    });
});

Task("Build")
    .IsDependentOn("Restore")
    .Does<BuildData>((context, data) =>
{
    DotNetBuild(data.SolutionFile.FullPath, new DotNetBuildSettings
    {
        MSBuildSettings = data.MSBuildSettings,
        NoRestore = true
    });
});

Task("Test")
    .IsDependentOn("Build")
    .Does<BuildData>((context, data) =>
{
    DotNetTest(data.SolutionFile.FullPath, new DotNetTestSettings
    {
        MSBuildSettings = data.MSBuildSettings,
        NoBuild = true,
        NoRestore = true
    });
});

Task("Pack")
    .IsDependentOn("Test")
    .Does<BuildData>((context, data) =>
{
    DotNetPack(data.SolutionFile.FullPath, new DotNetPackSettings
    {
        MSBuildSettings = data.MSBuildSettings,
        NoBuild = true,
        NoRestore = true,
        OutputDirectory = data.ArtifactsDirectory
    });
});

Task("Upload-Artifacts")
    .IsDependentOn("Pack")
    .Does<BuildData>(async (context, data) =>
{
    string artifactName = $"nuget-packages-{Context.Environment.Platform.Family:F}";
    Information("Uploading artifacts to build system with name: {0}", artifactName);
    switch(BuildSystem.Provider)    {
        case Cake.Common.Build.BuildProvider.AzurePipelines:
            AzurePipelines.Commands.UploadArtifactDirectory(data.ArtifactsDirectory, artifactName);
            break;
        case Cake.Common.Build.BuildProvider.GitHubActions:
            await GitHubActions.Commands.UploadArtifact(data.ArtifactsDirectory, artifactName);
            break;
        default:
            Information("No artifact upload configured for this build system.");
            break;
    }
});


Task("AzurePipelines")
    .IsDependentOn("Upload-Artifacts");

Task("GitHubActions")
    .IsDependentOn("Upload-Artifacts");

//////////////////////////////////////////////////////////////////////
// EXECUTION
//////////////////////////////////////////////////////////////////////

RunTarget(target); 

public record BuildData(
    string Configuration,
    string Version,
    DotNetMSBuildSettings MSBuildSettings,
    DirectoryPath ArtifactsDirectory,
    FilePath SolutionFile);