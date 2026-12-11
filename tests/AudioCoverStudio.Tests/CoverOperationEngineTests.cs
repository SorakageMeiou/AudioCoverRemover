using ATL;
using AudioCoverStudio.Core.Models;
using AudioCoverStudio.Core.Services;
using Xunit;

namespace AudioCoverStudio.Tests;

public sealed class CoverOperationEngineTests : IDisposable
{
    private readonly string _tempDir;

    public CoverOperationEngineTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "acs_tests_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
            // Ignore cleanup locks
        }
    }

    [Fact]
    public void ImageHeaderReader_ParsesPngDimensions()
    {
        var png = AudioFixtureFactory.CreateMinimalPng();
        var (w, h, mime, ext) = ImageHeaderReader.Inspect(png);

        Assert.Equal(2, w);
        Assert.Equal(3, h);
        Assert.Equal("image/png", mime);
        Assert.Equal(".png", ext);
    }

    [Fact]
    public async Task RemoveAllCovers_PreservesMetadataTags_OnMp3AndFlac()
    {
        var mp3Path = Path.Combine(_tempDir, "track.mp3");
        var flacPath = Path.Combine(_tempDir, "track.flac");
        AudioFixtureFactory.CreateMinimalMp3(mp3Path);
        AudioFixtureFactory.CreateMinimalFlac(flacPath);

        var png = AudioFixtureFactory.CreateMinimalPng();
        foreach (var path in new[] { mp3Path, flacPath })
        {
            var t = new Track(path, true)
            {
                Title = "Nocturne",
                Artist = "Studio Artist",
                Album = "Monochrome"
            };
            t.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.Front));
            Assert.True(t.Save());
        }

        var entries = await FileScanner.ScanEntriesAsync([_tempDir], recursive: false);
        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.Equal(1, e.CoverCount));

        var engine = new CoverOperationEngine();
        var results = await engine.ExecuteBatchAsync(entries, new BatchOptions
        {
            Mode = OperationMode.RemoveAllCovers,
            OutputMode = OutputMode.InPlace,
            CreateBackup = true
        });

        Assert.All(results, r => Assert.Equal(ProcessingStatus.Completed, r.Status));

        // Verify covers are gone, tags are intact, and .bak files exist
        foreach (var path in new[] { mp3Path, flacPath })
        {
            var inspected = AudioInspector.Inspect(path);
            Assert.Equal(0, inspected.CoverCount);
            Assert.Equal("Nocturne", inspected.Title);
            Assert.Equal("Studio Artist", inspected.Artist);
            Assert.Equal("Monochrome", inspected.Album);
            Assert.True(File.Exists(path + ".bak"));
        }
    }

    [Fact]
    public async Task KeepFrontCoverOnly_RemovesExtraArtworks()
    {
        var mp3Path = Path.Combine(_tempDir, "multi.mp3");
        AudioFixtureFactory.CreateMinimalMp3(mp3Path);
        var png = AudioFixtureFactory.CreateMinimalPng();

        var track = new Track(mp3Path, true);
        track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.Front));
        track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.Back));
        track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.CD));
        Assert.True(track.Save());

        var entry = AudioInspector.Inspect(mp3Path);
        Assert.Equal(3, entry.CoverCount);

        var engine = new CoverOperationEngine();
        var results = await engine.ExecuteBatchAsync([entry], new BatchOptions
        {
            Mode = OperationMode.KeepFrontCoverOnly,
            OutputMode = OutputMode.InPlace
        });

        Assert.Equal(ProcessingStatus.Completed, results[0].Status);
        var after = AudioInspector.Inspect(mp3Path);
        Assert.Equal(1, after.CoverCount);
        Assert.Equal(CoverPictureType.Front, after.Pictures[0].PictureType);
    }

    [Fact]
    public async Task DryRun_DoesNotModifyFilesOnDisk()
    {
        var mp3Path = Path.Combine(_tempDir, "dry.mp3");
        AudioFixtureFactory.CreateMinimalMp3(mp3Path);
        var png = AudioFixtureFactory.CreateMinimalPng();

        var track = new Track(mp3Path, true);
        track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.Front));
        Assert.True(track.Save());

        var beforeBytes = await File.ReadAllBytesAsync(mp3Path);
        var entry = AudioInspector.Inspect(mp3Path);

        var engine = new CoverOperationEngine();
        var results = await engine.ExecuteBatchAsync([entry], new BatchOptions
        {
            Mode = OperationMode.RemoveAllCovers,
            DryRun = true
        });

        Assert.Equal(ProcessingStatus.Simulated, results[0].Status);
        Assert.True(results[0].DeltaBytes < 0);
        var afterBytes = await File.ReadAllBytesAsync(mp3Path);
        Assert.Equal(beforeBytes, afterBytes);
    }

    [Fact]
    public async Task ExportAndRemove_PreservesImageAndStripsTrack()
    {
        var subDir = Path.Combine(_tempDir, "AlbumA");
        Directory.CreateDirectory(subDir);
        var mp3Path = Path.Combine(subDir, "song.mp3");
        AudioFixtureFactory.CreateMinimalMp3(mp3Path);
        var png = AudioFixtureFactory.CreateMinimalPng();

        var track = new Track(mp3Path, true) { Artist = "ArtistX", Album = "AlbumY" };
        track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.Front));
        Assert.True(track.Save());

        var exportDir = Path.Combine(_tempDir, "Exports");
        var outDir = Path.Combine(_tempDir, "CleanAudio");

        var entries = await FileScanner.ScanEntriesAsync([_tempDir], recursive: true);
        var engine = new CoverOperationEngine();
        var results = await engine.ExecuteBatchAsync(entries, new BatchOptions
        {
            Mode = OperationMode.ExportAndRemove,
            ExportDirectory = exportDir,
            ExportNaming = ExportNamingRule.TrackName,
            OutputMode = OutputMode.OutputDirectory,
            OutputDirectory = outDir
        });

        Assert.Equal(ProcessingStatus.Completed, results[0].Status);
        Assert.Equal(1, results[0].ExportedFilesCount);

        var exportedImage = Path.Combine(exportDir, "song.png");
        Assert.True(File.Exists(exportedImage));
        Assert.Equal(png, await File.ReadAllBytesAsync(exportedImage));

        // Output audio preserves folder structure AlbumA/song.mp3 and has 0 covers
        var cleanAudio = Path.Combine(outDir, "AlbumA", "song.mp3");
        Assert.True(File.Exists(cleanAudio));
        Assert.Equal(0, AudioInspector.Inspect(cleanAudio).CoverCount);
        // Original file untouched
        Assert.Equal(1, AudioInspector.Inspect(mp3Path).CoverCount);
    }

    [Fact]
    public async Task EmbedCover_AutoDiscoversFolderCover()
    {
        var albumDir = Path.Combine(_tempDir, "Disc");
        Directory.CreateDirectory(albumDir);
        var wavPath = Path.Combine(albumDir, "intro.wav");
        AudioFixtureFactory.CreateMinimalWav(wavPath);
        var png = AudioFixtureFactory.CreateMinimalPng();
        await File.WriteAllBytesAsync(Path.Combine(albumDir, "cover.png"), png);

        var entry = AudioInspector.Inspect(wavPath);
        Assert.Equal(0, entry.CoverCount);

        var engine = new CoverOperationEngine();
        var results = await engine.ExecuteBatchAsync([entry], new BatchOptions
        {
            Mode = OperationMode.EmbedCover,
            AutoDiscoverFolderCover = true,
            EmbedPictureType = CoverPictureType.Front
        });

        Assert.Equal(ProcessingStatus.Completed, results[0].Status);
        var updated = AudioInspector.Inspect(wavPath);
        Assert.Equal(1, updated.CoverCount);
        Assert.Equal(png, updated.Pictures[0].Data);
    }

    [Fact]
    public async Task RestoreBackup_RestoresOriginalCover()
    {
        var mp3Path = Path.Combine(_tempDir, "restore.mp3");
        AudioFixtureFactory.CreateMinimalMp3(mp3Path);
        var png = AudioFixtureFactory.CreateMinimalPng();
        var t = new Track(mp3Path, true);
        t.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.Front));
        t.Save();

        var entry = AudioInspector.Inspect(mp3Path);
        var engine = new CoverOperationEngine();
        await engine.ExecuteBatchAsync([entry], new BatchOptions
        {
            Mode = OperationMode.RemoveAllCovers,
            CreateBackup = true
        });
        Assert.Equal(0, AudioInspector.Inspect(mp3Path).CoverCount);

        Assert.True(await engine.RestoreBackupAsync(mp3Path));
        Assert.Equal(1, AudioInspector.Inspect(mp3Path).CoverCount);
        Assert.False(File.Exists(mp3Path + ".bak"));
    }

    [Fact]
    public async Task StripAllMetadata_RemovesTagsAndCovers_AndExportsReports()
    {
        var mp3Path = Path.Combine(_tempDir, "privacy.mp3");
        AudioFixtureFactory.CreateMinimalMp3(mp3Path);
        var png = AudioFixtureFactory.CreateMinimalPng();

        var t = new Track(mp3Path, true)
        {
            Title = "Secret",
            Artist = "Private",
            Album = "Hidden"
        };
        t.EmbeddedPictures.Add(PictureInfo.fromBinaryData(png, PictureInfo.PIC_TYPE.Front));
        Assert.True(t.Save());

        var entry = AudioInspector.Inspect(mp3Path);
        var engine = new CoverOperationEngine();
        var results = await engine.ExecuteBatchAsync([entry], new BatchOptions
        {
            Mode = OperationMode.StripAllMetadata,
            OutputMode = OutputMode.InPlace
        });

        Assert.Equal(ProcessingStatus.Completed, results[0].Status);
        var after = AudioInspector.Inspect(mp3Path);
        Assert.Equal(0, after.CoverCount);
        Assert.Equal(string.Empty, after.MetadataFormat);
        Assert.Equal(string.Empty, after.Title);
        Assert.Equal(string.Empty, after.Artist);
        Assert.Equal(string.Empty, after.Album);

        var csvPath = Path.Combine(_tempDir, "report.csv");
        var jsonPath = Path.Combine(_tempDir, "report.json");
        await ReportExporter.ExportCsvAsync(csvPath, [after]);
        await ReportExporter.ExportJsonAsync(jsonPath, [after]);
        Assert.True(File.Exists(csvPath));
        Assert.True(File.Exists(jsonPath));
    }
}
