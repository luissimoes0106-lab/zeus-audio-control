using NAudio.Wave;
using ZeusAudioControl;

var tests = new (string, Action)[]
{
    ("Passive HID capture accepts only the observed receiver collection", () =>
    {
        Check(H510Diagnostics.IsPassiveTarget(0x2A, 0xF100, 0, 13, 65, 0));
        Check(!H510Diagnostics.IsPassiveTarget(0x2B, 0xF100, 0, 13, 65, 0));
        Check(!H510Diagnostics.IsPassiveTarget(0x2A, 0x0C, 1, 3, 0, 0));
        Check(!H510Diagnostics.IsPassiveTarget(0x2A, 0xF100, 0, 13, 65, 1));
    }),
    ("Smart Voice preserves 18 percent suppression and respects priority", () =>
    {
        var baseline = new StudioProfile(4, true, true, true, -46, true, 2, 18, Limiter: .3);
        Check(VoiceRules.Preset("discord", baseline) is { Noise: 18, Limiter: .3, AutomaticGain: true });
        Check(VoiceRules.Preset("custom", baseline) == baseline);
        var links = new[] { new VoiceAssociation("C:/one.exe", "obs", 1), new VoiceAssociation("C:/two.exe", "meet", 9) };
        Check(VoiceRules.Match(links, ["C:/one.exe", "c:/TWO.exe"])?.Preset == "meet");
        Check(VoiceRules.Match(links, ["D:/two.exe"]) is null);
    }),
    ("Four-stage calibration uses all speech levels and refuses clipping", () =>
    {
        var baseline = new StudioProfile(4, true, true, true, -46, true, 2, 18);
        VoiceMeasurement[] measures = [new(-60, -50), new(-38, -30), new(-27, -18), new(-18, -9)];
        var result = VoiceRules.Calibrate(baseline, measures);
        Check(result.Gain == 3 && result.Threshold == -52 && result.Noise == 18 && result.Limiter <= .35);
        measures[3] = new(-18, 0);
        try { VoiceRules.Calibrate(baseline, measures); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Calibration accepted clipping.");
    }),
    ("Live voice switches limiter on the same stream after a short fade", () =>
    {
        var profile = new StudioProfile(0, false, false, false, -45, false, 0);
        var source = new Signal(1, _ => 1);
        var voice = new LiveVoice(source, profile);
        var data = new float[4800];
        Check(voice.Read(data, 0, data.Length) == data.Length);
        var original = data[^1];
        voice.Set(profile with { Limiter = .20 });
        Check(voice.Read(data, 0, data.Length) == data.Length);
        Check(Math.Abs(data[0] - original) < .0001);
        Check(data[^1] < .20 && data[^1] > .14);
    }),
    ("Gaming presets differ and an exited game restores the prior profile", () =>
    {
        var fps = GamingRules.Preset("fps");
        var immersive = GamingRules.Preset("immersive");
        Check(fps[6] > immersive[6] && immersive[1] > fps[1] && immersive[10] > fps[10]);
        GamingBinding[] bindings = [new("C:/one.exe", "fps", 1), new("C:/two.exe", "immersive", 5)];
        Check(GamingRules.Match(bindings, ["c:/ONE.exe", "C:/two.exe"])?.Preset == "immersive");
        Check(GamingRules.Match(bindings, ["D:/two.exe"]) is null);
        Check(GamingRules.RouteEq(null, fps, immersive) == fps);
        Check(GamingRules.RouteEq(null, null, immersive) == immersive);
        Check(GamingRules.RouteEq(immersive, fps, null) == immersive);
    }),
    ("Gaming Voice AGC lifts quiet speech while leaving background below the gate", () =>
    {
        float Measure(bool automaticGain, float amplitude)
        {
            var input = new Signal(1, i => amplitude * MathF.Sin(i * MathF.PI * 2 * 600 / 48000));
            var voice = new TestGainProvider(input, 1, true, true, true, -43, true, 0, 0, automaticGain: automaticGain);
            var data = new float[96000];
            voice.Read(data, 0, data.Length);
            return data.Skip(48000).Max(Math.Abs);
        }
        Check(Measure(true, .035f) > 1.25f * Measure(false, .035f));
        Check(Measure(true, .001f) <= Measure(false, .001f) * 1.05f);
        Check(Measure(true, .9f) <= .35f);
    }),
    ("H510 diagnostics matches the exact receiver pair", () =>
    {
        Check(H510Diagnostics.IsReceiverPath("#HID#VID_040B&PID_0897&MI_03#collection"));
        Check(H510Diagnostics.IsReceiverPath(@"USB\VID_040B&PID_0897\receiver"));
        Check(!H510Diagnostics.IsReceiverPath("#HID#VID_040B&PID_08970#collection"));
        Check(!H510Diagnostics.IsReceiverPath("#HID#VID_040B#PID_0897#collection"));
    }),
    ("Battery preserves zero and rejects readings outside the hardware range", () =>
    {
        Check(IntelligenceRules.BatteryPercent(0) == 0 && IntelligenceRules.BatteryPercent(100) == 100);
        Check(IntelligenceRules.BatteryPercent(255) is null && IntelligenceRules.BatteryPercent(null) is null);
    }),
    ("Foreground rules honor full executable path and priority", () =>
    {
        AppProfile[] profiles = [new("C:/game.exe", "low", 1), new("C:/game.exe", "high", 5)];
        Check(IntelligenceRules.ForegroundProfile("c:/GAME.exe", profiles)?.File == "high");
        Check(IntelligenceRules.ForegroundProfile("D:/game.exe", profiles) is null);
    }),
    ("Hearing limit clamps unsafe values and calibration rejects clipped speech", () =>
    {
        Check(IntelligenceRules.Limit(85, 60) == 60 && IntelligenceRules.Limit(double.NaN, 60) == 0);
        var baseline = new StudioProfile(0, false, true, false, -45, false, 2);
        var profile = IntelligenceRules.Calibrate(baseline, -60, -30, -12);
        Check(profile.Gain == 6 && profile.Threshold == -52 && profile.Compressor);
        try { IntelligenceRules.Calibrate(baseline, -60, -30, 0); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Clipped speech accepted.");
    }),
    ("Playback protection caps a sudden peak even when Smart Volume is enabled", () =>
    {
        var output = new RouteDynamics(new Signal(1, i => i == 3000 ? 1f : .01f), false, true, .85f, () => .15f);
        var samples = new float[6000];
        output.Read(samples, 0, samples.Length);
        Check(samples.Max(Math.Abs) <= .15f && samples[3000] >= .14f);
        Check(samples[3001] < .01f);
    }),
    ("Simultaneous routing requires distinct cable containers and rejects unknown topology", () =>
    {
        var cable = Guid.NewGuid();
        var headset = Guid.NewGuid();
        var playback = new RouteEndpoints(RouteKind.Playback, "in-a", "speakers", cable, headset);
        var voice = new RouteEndpoints(RouteKind.Microphone, "microphone", "out-b", headset, Guid.NewGuid());
        Check(RouteSafety.CanStart(voice, [playback]));
        Check(!RouteSafety.CanStart(voice with { OutputDevice = cable }, [playback]));
        Check(!RouteSafety.CanStart(voice with { OutputDevice = null }, [playback]));
        Check(!RouteSafety.CanStart(playback, [playback]));
        Check(!RouteSafety.CanStart(voice with { Kind = RouteKind.Headphones }, [playback]));
    }),
    ("Updates verify bytes, reject tampering and recover a previous copy", () =>
    {
        var root = Directory.CreateTempSubdirectory("zeus-updater-").FullName;
        try
        {
            var exe = Path.Combine(root, "app.exe");
            File.WriteAllBytes(exe, [1, 2, 3]);
            var backup = Path.Combine(root, "Backup");
            var restored = Path.Combine(root, "Recovered");
            UpdateFiles.Backup(exe, root, backup, default).GetAwaiter().GetResult();
            UpdateFiles.Recover(backup, restored, default).GetAwaiter().GetResult();
            Check(File.ReadAllBytes(Path.Combine(restored, "ZeusAudioControl.exe")).SequenceEqual(new byte[] { 1, 2, 3 }));
            File.WriteAllBytes(Path.Combine(backup, "ZeusAudioControl.exe"), [9, 2, 3]);
            var rejected = Path.Combine(root, "Rejected");
            try { UpdateFiles.Recover(backup, rejected, default).GetAwaiter().GetResult(); }
            catch (InvalidDataException)
            {
                Check(!Directory.Exists(rejected) && !Directory.EnumerateDirectories(root, "Rejected.*.partial").Any());
                return;
            }
            throw new Exception("Tampered backup accepted.");
        }
        finally { Directory.Delete(root, true); }
    }),
    ("Offline settings backup preserves legacy library profiles and rejects tampering", () =>
    {
        var root = Directory.CreateTempSubdirectory("zeus-settings-").FullName;
        try
        {
            var profiles = Directory.CreateDirectory(Path.Combine(root, "Profiles")).FullName;
            var profile = Path.Combine(profiles, "Voz Antiga.json");
            var studio = new StudioProfile(4, true, true, true, -46, true, 2, 18);
            ProfileFile.Write(profile, studio);
            var backup = Path.Combine(root, "Backup");
            var restored = Path.Combine(root, "Restored");
            UpdateFiles.Backup(null, root, backup, default).GetAwaiter().GetResult();
            UpdateFiles.Recover(backup, restored, default, includeExecutable: false).GetAwaiter().GetResult();
            Check(!File.Exists(Path.Combine(restored, "ZeusAudioControl.exe")));
            Check(ExportedProfile.Load(Path.Combine(restored, "Profiles", "Voz Antiga.json")).Voice == studio);
            File.WriteAllText(Path.Combine(backup, "Profiles", "Voz Antiga.json"), "{}");
            var rejected = Path.Combine(root, "Rejected");
            try { UpdateFiles.Recover(backup, rejected, default, includeExecutable: false).GetAwaiter().GetResult(); }
            catch (InvalidDataException)
            {
                Check(!Directory.Exists(rejected) && !Directory.EnumerateDirectories(root, "Rejected.*.partial").Any());
                return;
            }
            throw new Exception("Tampered library profile accepted.");
        }
        finally { Directory.Delete(root, true); }
    }),
    ("Voice Shield attenuates steady noise without a separate signal chain", () =>
    {
        float Tail(bool shield)
        {
            var input = new Signal(1, i => .018f * MathF.Sin(i * 2 * MathF.PI * 150 / 48000));
            var voice = new TestGainProvider(input, 1, true, false, false, -45, false, 0, 0, shield: shield);
            var data = new float[48000];
            voice.Read(data, 0, data.Length);
            return data.Skip(24000).Max(Math.Abs);
        }
        Check(Tail(true) < .6 * Tail(false));
    }),
    ("Route buffer bounds latency, counts drops and fills underflow with silence", () =>
    {
        var buffer = new RouteBuffer(WaveFormat.CreateIeeeFloatWaveFormat(1000, 1), 40);
        var data = Enumerable.Range(0, 200).Select(i => (byte)i).ToArray();
        buffer.Write(data, 120);
        buffer.Write(data, 120);
        Check(buffer.Overflows == 1 && buffer.BufferedMilliseconds <= 40);
        var destination = new byte[160];
        Check(buffer.Read(destination, 0, 160) == 160);
        Check(buffer.Read(destination, 0, 160) == 160);
        Check(buffer.Underflows > 0 && destination.All(value => value == 0));
    }),
    ("Bounded buffer survives repeated capture and render drift", () =>
    {
        var buffer = new RouteBuffer(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2), 100);
        var packet = new byte[480 * 8];
        for (var i = 0; i < 10000; i++)
        {
            buffer.Write(packet, packet.Length);
            if (i % 37 != 0) buffer.Read(packet, 0, packet.Length);
            Check(buffer.BufferedMilliseconds <= 100);
        }
        Check(buffer.Overflows > 0);
    }),
    ("Playback dynamics bounds overload and normalizes a quiet stable signal", () =>
    {
        var limiter = new RouteDynamics(new Signal(1, _ => 5f), false, false, .85f);
        var data = new float[48000];
        limiter.Read(data, 0, data.Length);
        Check(data.All(sample => sample == .85f));
        var normalizer = new RouteDynamics(new Signal(1, _ => .04f), false, true, .85f);
        normalizer.Read(data, 0, data.Length);
        Check(data[^1] > .06f && data[^1] <= .08f);
    }),
    ("Spatialization delays the contralateral surround signal", () =>
    {
        var spatial = new StereoSpatializer(new Signal(6, i => i == 4 ? 1f : 0f));
        var data = new float[500];
        Check(spatial.Read(data, 0, data.Length) == data.Length);
        Check(data[0] > 0 && data[1] == 0 && data[2 * 192 + 1] > 0);
    }),
    ("Channel test puts a tone only in the addressed channel", () =>
    {
        var bytes = StereoSignal.Create(5, 8, 48000);
        Check(bytes.Length == 24000 * 16);
        Check(BitConverter.ToInt16(bytes, 16 * 80 + 10) != 0);
        Check(Enumerable.Range(0, 8).Where(channel => channel != 5)
            .All(channel => BitConverter.ToInt16(bytes, 16 * 80 + channel * 2) == 0));
    }),

    ("EQ attenuates peaks without leaking between channels", () =>
    {
        var eq = new LocalEq(new Signal(2, i => i % 2 == 0 ? 4f : 0f),
            [1000], [9], 3);
        var buffer = new float[2049];
        Check(eq.Read(buffer, 1, 2048) == 2048);
        for (var i = 1; i < buffer.Length; i += 2)
            Check(Math.Abs(buffer[i]) <= .85f && buffer[i + 1] == 0);
    }),
    ("Microphone high-pass attenuates rumble", () =>
    {
        float Rms(int hz)
        {
            var voice = new TestGainProvider(new Signal(1, i => .1f * MathF.Sin(i * 2 * MathF.PI * hz / 48000)),
                1, true, true, false, -45, false, 0, 0);
            var data = new float[48000];
            voice.Read(data, 0, data.Length);
            return MathF.Sqrt(data.Skip(24000).Select(v => v * v).Average());
        }
        Check(Rms(20) < Rms(1000) / 8);
    }),
    ("EQ audibly boosts the configured band relative to unrelated frequencies", () =>
    {
        float Rms(int hz, double gain)
        {
            var eq = new LocalEq(new Signal(1, i => .1f * MathF.Sin(i * 2 * MathF.PI * hz / 48000)),
                [1000], [gain], 0);
            var data = new float[48000];
            eq.Read(data, 0, data.Length);
            return MathF.Sqrt(data.Skip(24000).Select(v => v * v).Average());
        }
        Check(Rms(1000, 9) > 2 * Rms(4000, 9));
    }),
    ("EQ changes apply on the next audio read without reopening the source", () =>
    {
        var input = new Signal(1, i => .15f * MathF.Sin(i * 2 * MathF.PI * 1000 / 48000));
        var eq = new LocalEq(input, [1000], [0], 0);
        var data = new float[48000];
        eq.Read(data, 0, data.Length);
        var before = data.Skip(24000).Max(Math.Abs);
        eq.SetGains([-12], 0);
        eq.Read(data, 0, data.Length);
        Check(data.Skip(24000).Max(Math.Abs) < before / 3);
    }),
    ("Voice gate attenuates constant low signals and limiter caps peaks", () =>
    {
        float Finish(float sample, bool gate)
        {
            var provider = new TestGainProvider(new Signal(1, _ => sample), 8,
                true, false, gate, -40, true, 0, 0);
            var data = new float[48000];
            provider.Read(data, 0, data.Length);
            return data[^1];
        }
        Check(Finish(.001f, true) < Finish(.001f, false) / 10);
        Check(Finish(1, false) <= .35f);
    }),
    ("Gate hold preserves quiet tails after a loud burst", () =>
    {
        float Tail(int hold)
        {
            var voice = new TestGainProvider(new Signal(1, i => i < 2400 ? .2f : .001f), 1,
                true, false, true, -26, false, 0, 0, 1, hold, 10);
            var data = new float[7200];
            voice.Read(data, 0, data.Length);
            return data[^1];
        }
        Check(Tail(200) > 10 * Tail(0));
    }),
    ("Noise reduction attenuates a steady low-frequency tone without removing a louder voice-like segment", () =>
    {
        float[] Process(double strength)
        {
            var signal = new Signal(1, i => .014f * MathF.Sin(i * 2 * MathF.PI * 150 / 48000)
                + (i < 48000 ? 0 : .18f * MathF.Sin(i * 2 * MathF.PI * 1000 / 48000)));
            var voice = new TestGainProvider(signal, 1, true, false, false, -45, false, 0, strength);
            var data = new float[72000];
            voice.Read(data, 0, data.Length);
            return data;
        }
        static double Energy(float[] data, int offset) =>
            data.Skip(offset).Take(8000).Average(value => value * value);
        var original = Process(0);
        var filtered = Process(100);
        Check(Energy(filtered, 30000) < Energy(original, 30000) * .1);
        Check(Energy(filtered, 64000) > Energy(original, 64000) * .65);
    }),
    ("Stereo test signal respects channel selection and fades boundaries", () =>
    {
        for (var side = 0; side <= 1; side++)
        {
            var pcm = StereoSignal.Create(side);
            var audible = false;
            for (var i = 0; i < pcm.Length; i += 4)
            {
                Check(BitConverter.ToInt16(pcm, i + (1 - side) * 2) == 0);
                audible |= BitConverter.ToInt16(pcm, i + side * 2) != 0;
            }
            Check(audible && BitConverter.ToInt32(pcm, 0) == 0 && BitConverter.ToInt32(pcm, pcm.Length - 4) == 0);
        }
    }),
    ("Plain and extensible channel masks are decoded", () =>
    {
        Check(ChannelLayout.GetMask(new WaveFormat(48000, 16, 2)) == 0);
        Check(ChannelLayout.GetMask(new WaveFormatExtensible(48000, 32, 8)) == 0xFF);
    }),
    ("Versioned and legacy profile import round-trip and reject malformed JSON", () =>
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var voice = new StudioProfile(6, true, true, true, -45, true, 2);
            var gains = new double[14];
            gains[3] = -5;
            ProfileFile.Write(path, new ExportedProfile(1, voice, gains));
            var imported = ExportedProfile.Load(path);
            Check(imported.Voice == voice && imported.Equalizer!.SequenceEqual(gains));
            ProfileFile.Write(path, voice);
            Check(ExportedProfile.Load(path) == new ExportedProfile(0, voice, null));
            File.WriteAllText(path, """{"Gain":6,"Enabled":true,"HighPass":true,"Gate":true,"Threshold":-45,"Compressor":true,"Presence":2}""");
            var legacy = ExportedProfile.Load(path).Voice;
            Check(legacy.Attack == 5 && legacy.Hold == 0 && legacy.Release == 150 && legacy.Ratio == 3);
            File.WriteAllText(path, "{");
            try { ExportedProfile.Load(path); }
            catch (System.Text.Json.JsonException) { return; }
            throw new Exception("Malformed profile accepted.");
        }
        finally { File.Delete(path); }
    }),
    ("Profile overwrite, import and malformed data", () =>
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            ProfileFile.Write(path, new[] { 2d, 3d });
            ProfileFile.Write(path, new[] { 1d });
            Check(ProfileFile.Read<double[]>(path).SequenceEqual(new[] { 1d }));
            File.WriteAllText(path, new string(' ', 65537));
            try { ProfileFile.Read<double[]>(path); }
            catch (InvalidDataException) { return; }
            throw new Exception("Oversized profile accepted.");
        }
        finally { File.Delete(path); }
    }),
    ("First-open backup protects saved profiles and is never overwritten", () =>
    {
        var root = Directory.CreateTempSubdirectory("zeus-protection-").FullName;
        try
        {
            var settings = Directory.CreateDirectory(Path.Combine(root, "Beta07")).FullName;
            var profiles = Directory.CreateDirectory(Path.Combine(settings, "Profiles")).FullName;
            var profilePath = Path.Combine(profiles, "Luis - Voz baixa.json");
            var studio = new StudioProfile(24, true, true, true, -50, true, 6, 36,
                CompressorThreshold: -28, Ratio: 4, Limiter: .35);
            ProfileFile.Write(profilePath, studio);
            ProfileFile.Write(Path.Combine(settings, "studio.json"), studio);
            var originalProfile = File.ReadAllBytes(profilePath);
            var legacy = Directory.CreateDirectory(Path.Combine(root, "Beta05")).FullName;
            File.WriteAllText(Path.Combine(legacy, "preferences.json"), "{}");

            var backup = DataProtection.EnsureFirstOpenBackup(settings, [legacy]);
            Check(backup is not null && Directory.Exists(backup));
            // Originais intactos e cópia fiel, incluindo legado.
            Check(File.ReadAllBytes(profilePath).SequenceEqual(originalProfile));
            Check(File.ReadAllBytes(Path.Combine(backup!, "Profiles", "Luis - Voz baixa.json"))
                .SequenceEqual(originalProfile));
            Check(File.Exists(Path.Combine(backup!, "studio.json")));
            Check(File.Exists(Path.Combine(backup!, "Legacy", "Beta05", "preferences.json")));
            var manifest = File.ReadAllText(Path.Combine(backup!, "SHA256SUMS.txt"));
            Check(manifest.Contains("Profiles/Luis - Voz baixa.json"));

            // Idempotente: mudar o perfil depois não sobrescreve o backup.
            ProfileFile.Write(profilePath, studio with { Gain = 1 });
            Check(DataProtection.EnsureFirstOpenBackup(settings, [legacy]) is null);
            Check(File.ReadAllBytes(Path.Combine(backup!, "Profiles", "Luis - Voz baixa.json"))
                .SequenceEqual(originalProfile));
            Check(!Directory.EnumerateDirectories(Path.Combine(settings, "Backups"), "*.partial").Any());

            // Instalação sem dados: nada a proteger, nenhum backup criado.
            var empty = Directory.CreateDirectory(Path.Combine(root, "Empty")).FullName;
            Check(DataProtection.EnsureFirstOpenBackup(empty) is null);
            Check(!Directory.Exists(DataProtection.BackupDirectory(empty)));
        }
        finally { Directory.Delete(root, true); }
    }),
    ("First-run seed configures a new user and never touches an existing one", () =>
    {
        var root = Directory.CreateTempSubdirectory("zeus-seed-").FullName;
        try
        {
            // Usuário novo: pasta nem existe ainda.
            var settings = Path.Combine(root, "Beta07");
            Check(FirstRunSeed.EnsureSeed(settings));
            var favorite = ExportedProfile.Load(
                Path.Combine(settings, "Profiles", "Voz destacada.json"));
            Check(favorite.Voice == FirstRunSeed.ReferenceVoice);
            Check(favorite.Equalizer!.SequenceEqual(FirstRunSeed.ReferenceEq));
            var competitive = ExportedProfile.Load(
                Path.Combine(settings, "Profiles", "Competitivo.json"));
            Check(competitive.Voice == FirstRunSeed.CompetitiveVoice);
            Check(competitive.Equalizer!.SequenceEqual(FirstRunSeed.ReferenceEq));
            Check(ProfileFile.Read<double[]>(Path.Combine(settings, "eq.json"))
                .SequenceEqual(FirstRunSeed.ReferenceEq));
            Check(ProfileFile.Read<StudioProfile>(Path.Combine(settings, "studio.json"))
                == FirstRunSeed.ReferenceVoice);
            Check(File.ReadAllText(Path.Combine(settings, "intelligence.json"))
                .Contains("Voz destacada"));
            // Nada do PC de origem: sem devices.json nem IDs de dispositivo.
            Check(!File.Exists(Path.Combine(settings, "devices.json")));

            // Segunda abertura: já semeado = usuário existente, intocado
            // mesmo se ele tiver mudado o perfil depois do seed.
            var profilePath = Path.Combine(settings, "Profiles", "Voz destacada.json");
            ProfileFile.Write(profilePath,
                new ExportedProfile(1, FirstRunSeed.ReferenceVoice with { Gain = 3 }, FirstRunSeed.ReferenceEq));
            var changed = File.ReadAllBytes(profilePath);
            Check(!FirstRunSeed.EnsureSeed(settings));
            Check(File.ReadAllBytes(profilePath).SequenceEqual(changed));

            // Usuário existente com um único ajuste salvo: nada é criado.
            var existing = Directory.CreateDirectory(Path.Combine(root, "Existing")).FullName;
            File.WriteAllText(Path.Combine(existing, "preferences.json"), "{}");
            Check(!FirstRunSeed.EnsureSeed(existing));
            Check(!File.Exists(Path.Combine(existing, "studio.json")));
            Check(!Directory.Exists(Path.Combine(existing, "Profiles")));

            // Dado só na pasta legada também bloqueia o seed.
            var fresh = Path.Combine(root, "Fresh");
            var legacy = Directory.CreateDirectory(Path.Combine(root, "Beta05")).FullName;
            var legacyProfiles = Directory.CreateDirectory(Path.Combine(legacy, "Profiles")).FullName;
            File.WriteAllText(Path.Combine(legacyProfiles, "Meu Perfil.json"), "{}");
            Check(!FirstRunSeed.EnsureSeed(fresh, [legacy]));
            Check(!Directory.Exists(fresh));
        }
        finally { Directory.Delete(root, true); }
    }),
    ("Home modes layer over saved settings without rewriting them", () =>
    {
        // Ajuste salvo do usuario (voz baixa): gate -50, compressor -28/4:1,
        // presenca 6, supressao 36, limitador no teto.
        var saved = new StudioProfile(24, true, true, true, -50, true, 6, 36,
            Attack: 4, Hold: 80, Release: 160, CompressorThreshold: -28, Ratio: 4, Limiter: .35);
        Check(HomeModes.All.Length == 4);
        // Jogar e Musica nao tocam na voz: base devolvida intacta.
        Check(HomeModes.VoiceFor(HomeMode.Jogar, saved) == saved);
        Check(HomeModes.VoiceFor(HomeMode.Musica, saved) == saved);
        Check(HomeModes.VoiceFor(HomeMode.None, saved) == saved);
        // Call/Stream derivam do ajuste atual e preservam supressao/limitador.
        Check(HomeModes.VoiceFor(HomeMode.Call, saved) is { Noise: 36, Limiter: .35, CompressorThreshold: -28 });
        Check(HomeModes.VoiceFor(HomeMode.Stream, saved) is { Noise: 36, Limiter: .35, Gate: false });
        // EQ somente como overlay: Jogar=FPS, Musica=musica, Call/Stream=null.
        Check(HomeModes.EqGains(HomeMode.Jogar)!.SequenceEqual(GamingRules.Preset("fps")));
        Check(HomeModes.EqGains(HomeMode.Musica) is { Length: 14 });
        Check(HomeModes.EqGains(HomeMode.Call) is null && HomeModes.EqGains(HomeMode.Stream) is null);
        // Prioridade do overlay e reversao ao desligar o modo.
        var home = HomeModes.EqGains(HomeMode.Musica);
        var manual = GamingRules.Preset("immersive");
        Check(HomeModes.RouteEq(home, manual, null, null) == home);
        Check(HomeModes.RouteEq(null, manual, null, null) == manual);
        // Encaixe do Passo 3: opcoes 1/2/3 do Jogar ja reservadas.
        var jogar = HomeModes.Definition(HomeMode.Jogar)!;
        Check(jogar.ProfileSlot == "jogar-equilibrado" &&
            jogar.SubOptions.SequenceEqual(new[] { "competitivo", "equilibrado", "imersivo" }));
        Check(HomeModes.Definition("call")?.VoicePreset == "discord");
        Check(HomeModes.Definition("inexistente") is null);
    }),
    ("Jogar options map saved profiles without rewriting them", () =>
    {
        var current = new StudioProfile(24, true, true, true, -50, true, 6, 36,
            Attack: 4, Hold: 80, Release: 160, CompressorThreshold: -28, Ratio: 4, Limiter: .35);
        var favoriteVoice = current with { Gain = 20 };
        var competitiveVoice = current with { Gain = 8, Threshold = -43, Presence = 3 };
        var competitiveEq = new double[] { -5, -4, -3, -2, 0, 2, 4, 4, 2, 0, 0 };
        var library = new[]
        {
            new SavedProfileSnapshot("Luis - Voz baixa", true, favoriteVoice, null),
            new SavedProfileSnapshot("CS2 - Competitivo", false, competitiveVoice, competitiveEq),
            new SavedProfileSnapshot("Luis 1", false, current with { Gain = 1 }, null)
        };

        // 1 Competitivo: voz e EQ do perfil salvo, EQ normalizado p/ 14.
        var one = HomeModes.ResolveJogar(JogarOption.Competitivo, current, library);
        Check(one.Source == JogarOptionSource.SavedProfile && one.SourceTitle == "CS2 - Competitivo");
        Check(one.Voice == competitiveVoice);
        Check(one.Eq.Length == 14 && one.Eq.Take(11).SequenceEqual(competitiveEq));

        // 2 Equilibrado: favorito intacto; sem EQ salvo, overlay FPS.
        var two = HomeModes.ResolveJogar(JogarOption.Equilibrado, current, library);
        Check(two.Source == JogarOptionSource.FavoriteProfile && two.SourceTitle == "Luis - Voz baixa");
        Check(two.Voice == favoriteVoice);
        Check(two.Eq.SequenceEqual(GamingRules.Preset("fps")));

        // 3 Imersivo sem perfil salvo: EQ imersivo + voz natural derivada
        // preservando supressao, limitador e limiar do compressor.
        var three = HomeModes.ResolveJogar(JogarOption.Imersivo, current, library);
        Check(three.Source == JogarOptionSource.DerivedPreset && three.SourceTitle is null);
        Check(three.Eq.SequenceEqual(GamingRules.Preset("immersive")));
        Check(three.Voice is { Noise: 36, Limiter: .35, CompressorThreshold: -28, Gate: false });

        // 3 Imersivo com perfil salvo compativel: mapeia em vez de inventar.
        var immersiveVoice = current with { Gain = 5 };
        var withImmersive = library.Concat(
            [new SavedProfileSnapshot("Filme Imersivo", false, immersiveVoice, null)]).ToArray();
        var threeSaved = HomeModes.ResolveJogar(JogarOption.Imersivo, current, withImmersive);
        Check(threeSaved.Source == JogarOptionSource.SavedProfile && threeSaved.Voice == immersiveVoice);

        // Biblioteca vazia: fallbacks seguros, ajuste atual intacto no 2.
        var emptyOne = HomeModes.ResolveJogar(JogarOption.Competitivo, current, []);
        Check(emptyOne.Source == JogarOptionSource.DerivedPreset &&
            emptyOne.Voice == VoiceRules.Preset("gaming", current));
        var emptyTwo = HomeModes.ResolveJogar(JogarOption.Equilibrado, current, []);
        Check(emptyTwo.Source == JogarOptionSource.CurrentSettings && emptyTwo.Voice == current);

        // Resolver nunca muta os snapshots da biblioteca.
        Check(library[1].Equalizer!.Length == 11 && library[0].Voice == favoriteVoice);
        Check(HomeModes.NormalizeEq(new double[5]) is null);
        Check(HomeModes.NormalizeEq(null) is null);
    }),
    ("Persistence restores routes safely and never reuses confirmation", () =>
    {
        var wireless = new EndpointIdentity("mic-wireless", "Microfone (3- H510-PRO Wireless headset)", "11111111-1111-1111-1111-111111111111");
        var usb = new EndpointIdentity("mic-usb", "Microfone (2- H510-PRO USB Gaming Headset)", "22222222-2222-2222-2222-222222222222");
        var cableIn = new EndpointIdentity("cable-in", "CABLE Input (VB-Audio Virtual Cable)", "33333333-3333-3333-3333-333333333333");
        var cableOut = new EndpointIdentity("cable-out", "CABLE Output (VB-Audio Virtual Cable)", "33333333-3333-3333-3333-333333333333");
        var inputs = new[] { wireless, usb, cableOut };
        var outputs = new[] { cableIn };
        SavedRouteState MicRoute(EndpointIdentity input, bool wasActive, string? confirmed) =>
            new(RouteKind.Microphone, input, cableIn, wasActive, confirmed);
        var confirmedWireless = Persistence.RouteFingerprint(RouteKind.Microphone, wireless.Id, cableIn.Id);

        // Mesma combinacao confirmada e ativa: religa sozinho apos reboot.
        var auto = Persistence.DecideRouteRestore(
            MicRoute(wireless, true, confirmedWireless), inputs, outputs, []);
        Check(auto.Action == RouteRestoreAction.AutoStart && auto.Input == wireless);

        // Idempotente: decidir de novo com a rota ja ativa nao duplica nem
        // inicia por cima (topologia ocupada bloqueia a segunda).
        var active = new RouteEndpoints(RouteKind.Microphone, wireless.Id, cableIn.Id,
            Guid.Parse(wireless.ContainerId!), Guid.Parse(cableIn.ContainerId!));
        Check(Persistence.DecideRouteRestore(
            MicRoute(wireless, true, confirmedWireless), inputs, outputs, [active]).Action
            == RouteRestoreAction.BlockedUnsafe);

        // Confirmacao NAO reaproveita para combinacao diferente (USB).
        Check(Persistence.DecideRouteRestore(
            MicRoute(usb, true, confirmedWireless), inputs, outputs, []).Action
            == RouteRestoreAction.NeedsConfirmation);
        // Nunca confirmada: pronta, falta confirmar (um clique na home).
        Check(Persistence.DecideRouteRestore(
            MicRoute(wireless, true, null), inputs, outputs, []).Action
            == RouteRestoreAction.NeedsConfirmation);

        // Endpoint sumiu: aguardar, sem inventar substituto.
        Check(Persistence.DecideRouteRestore(
            MicRoute(wireless, true, confirmedWireless), [usb, cableOut], outputs, []).Action
            == RouteRestoreAction.MissingEndpoint);

        // Usuario parou: so restaura a selecao, nao religa.
        Check(Persistence.DecideRouteRestore(
            MicRoute(wireless, false, confirmedWireless), inputs, outputs, []).Action
            == RouteRestoreAction.RestoreSelectionOnly);

        // Ciclo (entrada == saida) nunca inicia, mesmo confirmado.
        var loop = new SavedRouteState(RouteKind.Microphone, cableIn, cableIn, true,
            Persistence.RouteFingerprint(RouteKind.Microphone, cableIn.Id, cableIn.Id));
        Check(Persistence.DecideRouteRestore(loop, [cableIn], outputs, []).Action
            == RouteRestoreAction.BlockedUnsafe);

        // ID mudou mas nome unico igual: resolve pelo nome e pede
        // confirmacao de novo (combinacao nova).
        var renamed = wireless with { Id = "mic-wireless-novo-id" };
        var byName = Persistence.DecideRouteRestore(
            MicRoute(wireless, true, confirmedWireless), [renamed, cableOut], outputs, []);
        Check(byName.Action == RouteRestoreAction.NeedsConfirmation && byName.Input == renamed);
        // Nome ambiguo nao resolve.
        Check(Persistence.ResolveEndpoint(wireless, [renamed, wireless with { Id = "outro" }]) is null);

        // Cabo x wireless: USB presente = cabeado (wireless mudo cabeado);
        // so wireless = sem cabo; duplicado do mesmo transporte = ambiguo.
        Check(Persistence.ClassifyHeadset(usb.Name) == HeadsetTransport.Usb);
        Check(Persistence.ClassifyHeadset(wireless.Name) == HeadsetTransport.Wireless);
        Check(Persistence.ClassifyHeadset("CABLE Input") == HeadsetTransport.Unknown);
        var wired = Persistence.ChooseHeadsetEndpoint([wireless, usb], wireless.Id);
        Check(wired.Endpoint == usb && wired.Changed && !wired.Ambiguous);
        var unwired = Persistence.ChooseHeadsetEndpoint([wireless], usb.Id);
        Check(unwired.Endpoint == wireless && unwired.Changed);
        var settled = Persistence.ChooseHeadsetEndpoint([wireless, usb], usb.Id);
        Check(settled.Endpoint == usb && !settled.Changed);
        var duplicate = Persistence.ChooseHeadsetEndpoint(
            [usb, usb with { Id = "mic-usb-2" }], wireless.Id);
        Check(duplicate.Ambiguous && duplicate.Endpoint is null);
        Check(Persistence.ChooseHeadsetEndpoint([cableOut], null).Endpoint is null);

        // Autosave com debounce: rajada vira uma escrita so.
        var scheduler = new Persistence.AutosaveScheduler(TimeSpan.FromMilliseconds(700));
        var t0 = DateTimeOffset.UtcNow;
        scheduler.MarkDirty(t0);
        scheduler.MarkDirty(t0.AddMilliseconds(500));
        Check(!scheduler.ShouldSave(t0.AddMilliseconds(1000)));
        Check(scheduler.ShouldSave(t0.AddMilliseconds(1200)));
        scheduler.Saved();
        Check(!scheduler.Pending && !scheduler.ShouldSave(t0.AddHours(1)));

        // Mic mudo: silencio digital continuo alerta uma vez, sem spam;
        // sinal voltando limpa; rota inativa nunca alerta; voz baixa com
        // ambiente (-72 dBFS) nao dispara.
        var monitor = new Persistence.MicSilenceMonitor(TimeSpan.FromSeconds(20));
        Check(!monitor.Observe(true, -120, t0));
        Check(!monitor.Observe(true, -120, t0.AddSeconds(19)));
        Check(monitor.Observe(true, -120, t0.AddSeconds(20)));
        Check(monitor.AlertVisible);
        Check(!monitor.Observe(true, -120, t0.AddSeconds(60)));
        Check(!monitor.Observe(true, -40, t0.AddSeconds(61)));
        Check(!monitor.AlertVisible);
        Check(!monitor.Observe(true, -72, t0.AddSeconds(120)));
        Check(!monitor.Observe(false, -120, t0.AddSeconds(300)));
        var bySignal = new Persistence.MicSilenceMonitor(TimeSpan.FromSeconds(20));
        Check(!bySignal.ObserveLastSignal(true, null, t0, t0.AddSeconds(10)));
        Check(bySignal.ObserveLastSignal(true, null, t0, t0.AddSeconds(21)));
        Check(!bySignal.ObserveLastSignal(true, t0.AddSeconds(25), t0, t0.AddSeconds(26)));
        Check(!bySignal.AlertVisible);

        // Sessao salva e relida fiel (modo/opcao/rota/dispositivos).
        var root = Directory.CreateDirectory(Path.Combine(
            Path.GetTempPath(), "zeus-persistence-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var session = new SavedSessionState(SavedSessionState.CurrentVersion,
                "jogar", (int)JogarOption.Competitivo, RouteKind.Microphone,
                [MicRoute(wireless, true, confirmedWireless)], wireless, cableIn, t0);
            var path = Path.Combine(root, Persistence.SessionFileName);
            ProfileFile.Write(path, session);
            var loaded = ProfileFile.Read<SavedSessionState>(path);
            Check(loaded.HomeModeId == "jogar" && loaded.JogarOption == 1);
            Check(loaded.Route(RouteKind.Microphone)!.ConfirmationMatches);
            Check(loaded.PreferredInput == wireless);
        }
        finally { Directory.Delete(root, true); }
    }),
    ("AI noise reduction attenuates steady noise and falls back cleanly", () =>
    {
        var random = new Random(42);
        float Rms(float[] data, int skip) =>
            MathF.Sqrt(data.Skip(skip).Select(v => v * v).Average());
        if (!RnNoiseNative.Available)
        {
            // Without rnnoise.dll the stage must be a bit-exact passthrough.
            var plain = new AiNoiseProvider(new Signal(1, i => .1f * MathF.Sin(i * .1f)), 100);
            var data = new float[4800];
            Check(plain.Read(data, 0, data.Length) == data.Length);
            Check(Math.Abs(data[100] - .1f * MathF.Sin(100 * .1f)) < 1e-6);
            return;
        }
        using var ai = new AiNoiseProvider(
            new Signal(1, _ => (float)(random.NextDouble() * 2 - 1) * .08f), 100);
        var noisy = new float[48000 * 2];
        Check(ai.Read(noisy, 0, noisy.Length) == noisy.Length);
        // Steady broadband noise at -27 dBFS RMS in, RNNoise output far below.
        Check(Rms(noisy, 48000) < .015f);
        Check(ai.VoiceProbability is >= 0 and <= 1);
    }),
    ("AI noise profile defaults off and Discord preset enables it", () =>
    {
        var baseline = new StudioProfile(4, true, true, true, -46, true, 2, 18);
        Check(baseline.AiNoise == 0);
        Check(VoiceRules.Preset("discord", baseline).AiNoise == 70);
        Check(VoiceRules.Preset("custom", baseline).AiNoise == 0);
    }),
    ("Stereo widener keeps mono centered, boosts side and clamps", () =>
    {
        var mono = new StereoWidener(new Signal(2, i => .4f * MathF.Sin(i / 2 * .05f)));
        var data = new float[9600];
        mono.Read(data, 0, data.Length);
        for (var i = 4800; i < data.Length; i += 2)
            Check(Math.Abs(data[i] - data[i + 1]) < .001f);
        var wide = new StereoWidener(new Signal(2, i => i % 2 == 0 ? .3f : -.3f));
        var side = new float[9600];
        wide.Read(side, 0, side.Length);
        Check(side.Skip(4800).Max(Math.Abs) > .35f);
        Check(side.All(v => Math.Abs(v) <= 1f));
        var single = new StereoWidener(new Signal(1, _ => .5f));
        var one = new float[100];
        single.Read(one, 0, one.Length);
        Check(one.All(v => v == .5f));
    }),
    ("Headset detection recognizes any brand, transport and form", () =>
    {
        var jbl = HeadsetInfo.Parse("Fones de ouvido (JBL Tune 510BT)", "Bluetooth");
        Check(jbl.DisplayName == "JBL Tune 510BT" && jbl.Brand == "JBL");
        Check(jbl.Transport == HeadsetLink.Bluetooth && jbl.BatteryMayBeAvailable);
        Check(jbl.Form == HeadsetForm.OverEar && !jbl.IsH510);

        var h510 = HeadsetInfo.Parse("Headset (2- H510-PRO USB)", "USB");
        Check(h510.DisplayName == "H510-PRO USB" && h510.IsH510 && h510.Brand == "Redragon");
        Check(h510.Transport == HeadsetLink.Usb && !h510.BatteryMayBeAvailable);

        var buds = HeadsetInfo.Parse("Fones de ouvido (Galaxy Buds2 Pro)", null);
        Check(buds.Form == HeadsetForm.Earbuds && buds.Brand == "Samsung");

        var cable = HeadsetInfo.Parse("CABLE Input (VB-Audio Virtual Cable)", "USB");
        Check(cable.IsVirtual && !cable.BatteryMayBeAvailable);

        var speaker = HeadsetInfo.Parse("Alto-falantes (Realtek(R) Audio)", "HD Audio");
        Check(speaker.Form == HeadsetForm.Speaker && speaker.Transport == HeadsetLink.Wired);

        var wired = HeadsetInfo.Parse("Fones de ouvido (HyperX Cloud III)", "HD Audio");
        Check(wired.Brand == "HyperX" && wired.Form == HeadsetForm.OverEar);
        Check(HeadsetInfo.Parse(null, null).DisplayName.Length > 0);
    }),
    ("Headset battery matching pairs endpoint and Bluetooth names", () =>
    {
        Check(HeadsetInfo.NamesMatch("JBL Tune 510BT", "JBL Tune 510BT Hands-Free AG"));
        Check(HeadsetInfo.NamesMatch("Fones de ouvido (JBL Tune 510BT)", "JBL Tune 510BT"));
        Check(HeadsetInfo.NamesMatch("WH-1000XM5", "wh-1000xm5"));
        Check(!HeadsetInfo.NamesMatch("JBL Tune 510BT", "Sony WH-1000XM5 Hands-Free AG"));
        Check(!HeadsetInfo.NamesMatch("", "JBL Tune 510BT"));
        Check(IntelligenceRules.BatteryPercent(87) == 87);
        Check(IntelligenceRules.BatteryPercent(140) is null);
    }),
    ("First-run suggestion follows the detected headset", () =>
    {
        var buds = HeadsetInfo.FirstRunSuggestion(
            HeadsetInfo.Parse("Fones de ouvido (Galaxy Buds2 Pro)", "Bluetooth"));
        Check(buds.EqPreset == "music" && buds.NotePt.Contains("Galaxy Buds2 Pro"));
        var gaming = HeadsetInfo.FirstRunSuggestion(
            HeadsetInfo.Parse("Headset (HyperX Cloud III Wireless)", "USB"));
        Check(gaming.EqPreset == "fps");
        var virtualOut = HeadsetInfo.FirstRunSuggestion(
            HeadsetInfo.Parse("CABLE Input (VB-Audio Virtual Cable)", null));
        Check(virtualOut.EqPreset == "flat");
    }),
    ("Theme selector has five logos and falls back to red", () =>
    {
        Check(ThemeAccent.All.Length == 5);
        Check(ThemeAccent.All.Select(t => t.Key).Distinct().Count() == 5);
        Check(ThemeAccent.All.All(t => t.Logo.StartsWith("Assets/logo-") && t.Logo.EndsWith(".png")));
        Check(ThemeAccent.Parse("roxo").Name == "Roxo");
        Check(ThemeAccent.Parse(" AZUL ").Name == "Azul");
        Check(ThemeAccent.Parse("inexistente") == ThemeAccent.Default);
        Check(ThemeAccent.Parse(null).Key == "vermelho");
        // Preto + segunda cor: nenhum stop derivado de outro tema pode
        // ser vermelho-dominante (residuo do tema padrao nos gradientes).
        foreach (var theme in ThemeAccent.All.Where(t => t.Key != "vermelho"))
            foreach (var stop in theme.HeroStops.Concat(theme.ActiveStops).Concat(theme.SidebarStops))
            {
                var r = Convert.ToInt32(stop[1..3], 16);
                var g = Convert.ToInt32(stop[3..5], 16);
                var b = Convert.ToInt32(stop[5..7], 16);
                Check(!(r > 40 && r > g * 1.8 && r > b * 1.8)); // vermelho de verdade, nao amarelo
            }
        Check(ThemeAccent.Shade("#A855F7", 0) == "#000000");
        Check(ThemeAccent.Shade("#A855F7", 1) == "#A855F7");
    }),
    ("Auto updater picks newer public release and exact installer name", () =>
    {
        Check(UpdateCheck.TryParseTag("v0.13.0-beta", out var v, out var rev) && v == new Version(0, 13, 0) && rev == 0);
        Check(UpdateCheck.TryParseTag("v0.13.0-beta.2", out _, out rev) && rev == 2);
        Check(!UpdateCheck.TryParseTag("0.13", out _, out _));
        Check(!UpdateCheck.TryParseTag(null, out _, out _));
        Check(UpdateCheck.InstallerNameFor(new Version(0, 13, 0)) == "ZEUS-Audio-Control-Beta-0.13-Setup-x64.exe");
        Check(UpdateCheck.InstallerNameFor(new Version(0, 13, 1)) == "ZEUS-Audio-Control-Beta-0.13.1-Setup-x64.exe");
        Check(UpdateCheck.IsNewer("v0.13.0-beta", new Version(0, 13, 0), new Version(0, 12, 0, 0)));
        Check(!UpdateCheck.IsNewer("v0.12.0-beta", new Version(0, 12, 0), new Version(0, 12, 0, 0)));
        var json = "[{\"tag_name\":\"v0.14.0-beta\",\"draft\":true},{\"tag_name\":\"v0.13.0-beta\",\"draft\":false,\"prerelease\":true},{\"tag_name\":\"v0.12.0-beta\",\"draft\":false}]";
        var picked = UpdateCheck.SelectNewer(json, new Version(0, 12, 0, 0));
        Check(picked is not null && picked.Tag == "v0.13.0-beta");
        Check(picked!.InstallerName == "ZEUS-Audio-Control-Beta-0.13-Setup-x64.exe");
        Check(UpdateCheck.SelectNewer(json, new Version(0, 13, 0, 0)) is null);
        Check(UpdateCheck.SelectNewer("[]", new Version(0, 12, 0, 0)) is null);
        var hash = new string('a', 64);
        Check(UpdateFiles.HashFor(hash + "  " + picked.InstallerName + "\n", picked.InstallerName) == hash);
        // 1 clique exige Setup+SHA256SUMS na release; sem eles, mensagem clara (nunca só página)
        var full = "[{\"tag_name\":\"v0.13.5-beta\",\"name\":\"Beta 0.13.5\",\"body\":\"## Novidades\\n- Atualizar em 1 clique\\n- **Tema** preto+cor\",\"assets\":[{\"name\":\"ZEUS-Audio-Control-Beta-0.13.5-Setup-x64.exe\"},{\"name\":\"SHA256SUMS.txt\"}]}]";
        var rel = UpdateCheck.SelectNewer(full, new Version(0, 13, 4, 0));
        Check(rel is not null && rel.CanInstall && rel.DisplayVersion == "0.13.5");
        Check(rel!.Summary.Contains("Atualizar em 1 clique") && rel.Summary.Contains("Tema preto+cor"));
        var noSetup = "[{\"tag_name\":\"v0.13.5-beta\",\"assets\":[{\"name\":\"ZEUS-Audio-Control-Beta-0.13.5-Complete-x64.zip\"}]}]";
        var blocked = UpdateCheck.SelectNewer(noSetup, new Version(0, 13, 4, 0));
        Check(blocked is not null && !blocked.CanInstall);
        Check(UpdateCheck.SelectLatest(full)!.DisplayVersion == "0.13.5");
        Check(UpdateCheck.FormatVersion(new Version(0, 13, 0)) == "0.13");
        Check(UpdateCheck.SummarizeNotes(null) == "" && UpdateCheck.SummarizeNotes("  \n#  ") == "");
        Check(UpdateCheck.ParseAutoCheck(null) && UpdateCheck.ParseAutoCheck("on") && !UpdateCheck.ParseAutoCheck(" OFF "));
        Check(UpdateCheck.FormatAutoCheck(false) == "off");
    }),
    ("Account rules: admin is primary, user is common, session persists", () =>
    {
        Check(new AccountRules.User("1", "luis@x.com", "Luis", "admin").IsAdmin);
        Check(!new AccountRules.User("2", "arthur@x.com", "Arthur", "user").IsAdmin);
        Check(AccountRules.ValidEmail("arthur@x.com") && !AccountRules.ValidEmail("sem-arroba"));
        Check(AccountRules.ValidPassword("12345678") && !AccountRules.ValidPassword("curta"));
        var session = new AccountRules.SavedSession(
            new AccountRules.User("2", "arthur@x.com", "Arthur", "user"), 2000);
        Check(new AccountRules.User("1", "luis@x.com", "Luis", "admin").DisplayName == "Luis");
        Check(new AccountRules.User("3", "arthur@x.com", "", "user").DisplayName == "arthur");
        Check(AccountRules.SessionAlive(session, 1000));
        Check(!AccountRules.SessionAlive(session, 3000));
        Check(!AccountRules.SessionAlive(null, 1000));
        // Perfis prontos 0.14: Call/Meet presenca alta + IA leve;
        // Jogar/CS IA forte. Sem dado de dispositivo.
        Check(FirstRunSeed.ReferenceVoice.Presence == 6 && FirstRunSeed.ReferenceVoice.AiNoise == 33);
        Check(FirstRunSeed.CompetitiveVoice.AiNoise == 70 && FirstRunSeed.CompetitiveVoice.Noise == 80);
        Check(SetupWizardRules.StepCount == 6);
    }),
    ("Guided setup only auto-opens for a seeded first run", () =>
    {
        Check(SetupWizardRules.ShouldAutoOpen(seededFirstRun: true, state: null, uiSmoke: false));
        Check(!SetupWizardRules.ShouldAutoOpen(seededFirstRun: false, state: null, uiSmoke: false));
        Check(!SetupWizardRules.ShouldAutoOpen(true, new SetupWizardRules.State(true, false, null), false));
        Check(!SetupWizardRules.ShouldAutoOpen(true, new SetupWizardRules.State(false, true, null), false));
        Check(!SetupWizardRules.ShouldAutoOpen(true, null, uiSmoke: true));
    }),
    ("Guided setup detects VB-CABLE sides and refuses to guess duplicates", () =>
    {
        var ready = SetupWizardRules.CableStatus(
            ["Fones (JBL Tune 510BT)", "CABLE Input (VB-Audio Virtual Cable)"],
            ["Microfone (JBL Tune 510BT)", "CABLE Output (VB-Audio Virtual Cable)"]);
        Check(ready.Ready && !ready.Ambiguous);
        var missing = SetupWizardRules.CableStatus(["Fones (H510-PRO)"], ["Microfone (H510-PRO)"]);
        Check(!missing.Ready && !missing.Ambiguous);
        var duplicated = SetupWizardRules.CableStatus(
            ["CABLE Input (VB-Audio Virtual Cable)", "CABLE Input (VB-Audio Cable A)"],
            ["CABLE Output (VB-Audio Virtual Cable)"]);
        Check(!duplicated.Ready && duplicated.Ambiguous);
        Check(SetupWizardRules.IsVirtual("CABLE Output (VB-Audio Virtual Cable)"));
        Check(!SetupWizardRules.IsVirtual("Microfone (H510-PRO Wireless headset)"));
    }),
    ("Guided setup suggests a physical microphone, never the virtual cable", () =>
    {
        string[] names = ["CABLE Output (VB-Audio Virtual Cable)", "Microfone (H510-PRO)"];
        Check(SetupWizardRules.SuggestPhysicalIndex(names, defaultIndex: 0) == 1);
        Check(SetupWizardRules.SuggestPhysicalIndex(names, defaultIndex: 1) == 1);
        Check(SetupWizardRules.SuggestPhysicalIndex(["CABLE Output (VB-Audio Virtual Cable)"], 0) == -1);
        Check(SetupWizardRules.SuggestPhysicalIndex([], -1) == -1);
    }),
    ("Guided setup microphone verdict covers silent, quiet, good and clipping", () =>
    {
        Check(SetupWizardRules.Verdict(-60) == SetupWizardRules.MicVerdict.Silent);
        Check(SetupWizardRules.Verdict(-40) == SetupWizardRules.MicVerdict.TooQuiet);
        Check(SetupWizardRules.Verdict(-12) == SetupWizardRules.MicVerdict.Good);
        Check(SetupWizardRules.Verdict(-1) == SetupWizardRules.MicVerdict.Clipping);
        Check(SetupWizardRules.MeterValue(-60) == 0 && SetupWizardRules.MeterValue(0) == 100);
        Check(SetupWizardRules.SummaryPt("H510-PRO", "Microfone (H510-PRO)", routeRunning: true)
            .Contains("CABLE Output"));
        Check(SetupWizardRules.SummaryPt(null, null, routeRunning: false)
            .Contains("não iniciada"));
    }),
    ("Mouse FPS math: eDPI, cm360, converters, Windows state", () =>
    {
        Check(MouseRules.Edpi(800, 1.0) == 800);
        Check(Math.Abs(MouseRules.Cm360(800, 1.0) - 51.95) < 0.1);
        Check(Math.Abs(MouseRules.Cs2ToValorant(3.18) - 1.0) < 0.001);
        Check(MouseRules.PointerOneToOne(10) && !MouseRules.PointerOneToOne(12));
        Check(MouseRules.AccelerationOn("1") && !MouseRules.AccelerationOn("0"));
        Check(MouseRules.DoubleClickSuspect(40) && !MouseRules.DoubleClickSuspect(180));
        Check(MouseRules.ParseDeluxPower(new byte[]{0x03,0x3d,0x40,0x01,0x4d}) is { Percent: 77, Charging: false });
        Check(MouseRules.ParseDeluxPower(new byte[]{0x03,0x3d,0x40,0x03,0x46}) is { Percent: 70, Charging: true });
        Check(MouseRules.ParseDeluxPower(new byte[]{0x03,0x10,0x40,0x01,0x4d}) is null);
        Check(MouseRules.DelayDiagnosis.Length >= 8 && MouseRules.AntiSpinout.Length >= 5);
        Check(UpdateCheck.InstallerNamesFor(new Version(0,17,0)).Contains("ZEUS-Audio-Control-Beta-0.17-Setup-x64.exe") && UpdateCheck.InstallerNamesFor(new Version(0,17,0)).Contains("ZEUS-Audio-Control-Beta-0.17.0-Setup-x64.exe"));
        Check(MouseRules.GamePresets.Length >= 6 && MouseRules.GuideFor(MouseRules.GamePresets[0]).Contains("1000"));
        // Polling: 1 ms entre relatórios = 1000 Hz; amostra curta = sem número.
        Check(MouseRules.EstimatePollingHz(Enumerable.Range(0, 200).Select(i => (double)i).ToList()) == 1000);
        Check(MouseRules.EstimatePollingHz(Enumerable.Range(0, 200).Select(i => i * 8.0).ToList()) == 125);
        Check(MouseRules.EstimatePollingHz([0, 1, 2]) == 0);
        // Pausa no meio não derruba a mediana.
        var paused = Enumerable.Range(0, 100).Select(i => (double)i)
            .Concat(Enumerable.Range(0, 100).Select(i => 5000.0 + i)).ToList();
        Check(MouseRules.EstimatePollingHz(paused) == 1000);
    }),
};
var failures = 0;
foreach (var (name, test) in tests)
{
    try { test(); Console.WriteLine($"PASS {name}"); }
    catch (Exception error) { failures++; Console.Error.WriteLine($"FAIL {name}: {error}"); }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} passed");
return failures == 0 ? 0 : 1;

static void Check(bool condition)
{
    if (!condition) throw new Exception("Assertion failed.");
}

sealed class Signal(int channels, Func<int, float> sample) : ISampleProvider
{
    private int position;
    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(48000, channels);
    public int Read(float[] buffer, int offset, int count)
    {
        for (int i = offset; i < offset + count; i++) buffer[i] = sample(position++);
        return count;
    }
}
