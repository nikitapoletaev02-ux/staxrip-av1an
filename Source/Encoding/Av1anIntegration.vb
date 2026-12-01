Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions

Public Module Av1anIntegration
    Public Function GetEncoderName(encoder As VideoEncoder) As String
        If encoder Is Nothing Then Return Nothing

        If TypeOf encoder Is x264Enc Then Return "x264"
        If TypeOf encoder Is x265Enc Then Return "x265"

        If TypeOf encoder Is SvtAv1Enc OrElse
           TypeOf encoder Is SvtAv1EssentialEnc OrElse
           TypeOf encoder Is SvtAv1HdrEnc OrElse
           TypeOf encoder Is SvtAv1PsyexEnc OrElse
           TypeOf encoder Is SvtAv1TritiumEnc Then
            Return "svt-av1"
        End If

        If TypeOf encoder Is AOMEnc Then Return "aom"
        If TypeOf encoder Is Rav1e Then Return "rav1e"

        Return Nothing
    End Function

    Private Function GetEncoderPackage(encoder As VideoEncoder) As Package
        If TypeOf encoder Is x264Enc Then Return x264Enc.Package
        If TypeOf encoder Is x265Enc Then Return x265Enc.Package
        If TypeOf encoder Is SvtAv1Enc Then Return SvtAv1Enc.Package
        If TypeOf encoder Is SvtAv1EssentialEnc Then Return SvtAv1EssentialEnc.Package
        If TypeOf encoder Is SvtAv1HdrEnc Then Return SvtAv1HdrEnc.Package
        If TypeOf encoder Is SvtAv1PsyexEnc Then Return SvtAv1PsyexEnc.Package
        If TypeOf encoder Is SvtAv1TritiumEnc Then Return SvtAv1TritiumEnc.Package
        If TypeOf encoder Is AOMEnc Then Return AOMEnc.Package
        If TypeOf encoder Is Rav1e Then Return Rav1e.Package

        Return Nothing
    End Function

    Public Function GetCompatibilityError(encoder As VideoEncoder) As String
        If encoder Is Nothing Then
            Return "No video encoder is selected."
        End If

        If String.IsNullOrWhiteSpace(GetEncoderName(encoder)) Then
            Return "The selected StaxRip encoder is not supported by the legacy Av1an v0 CLI. Supported profiles are x264, x265, the SVT-AV1 variants, AOMEnc and rav1e."
        End If

        Return Nothing
    End Function

    Public Sub Encode(encoder As VideoEncoder)
        If p.Script Is Nothing Then
            Throw New ErrorAbortException("Av1an cannot start", "The current project has no active video script.")
        End If

        p.Script.Synchronize()

        Dim compatibilityError = GetCompatibilityError(encoder)
        If Not String.IsNullOrEmpty(compatibilityError) Then
            Throw New ErrorAbortException("Av1an cannot start", compatibilityError)
        End If

        If Not p.Script.IsVapourSynth Then
            Throw New ErrorAbortException(
                "Av1an requires VapourSynth",
                "The legacy Av1an CLI accepts VapourSynth scripts (.vpy/.py), but cannot consume an AviSynth script directly." &
                BR2 & "Switch this project to VapourSynth or disable Av1an for this job.")
        End If

        Dim inputPath = p.Script.Path
        Dim inputExtension = Path.GetExtension(inputPath)

        If Not inputExtension.Equals(".vpy", StringComparison.OrdinalIgnoreCase) AndAlso
           Not inputExtension.Equals(".py", StringComparison.OrdinalIgnoreCase) Then
            Throw New ErrorAbortException("Av1an input is not a VapourSynth script", inputPath)
        End If

        If Not File.Exists(inputPath) Then
            Throw New ErrorAbortException("Av1an input script is missing", inputPath)
        End If

        If String.IsNullOrWhiteSpace(p.TempDir) Then
            Throw New ErrorAbortException("Av1an temp directory is not configured", "The project temp directory is empty.")
        End If

        Dim executable = If(String.IsNullOrWhiteSpace(s.Av1anPath), "av1an.exe", Macro.Expand(s.Av1anPath.Trim()))
        executable = Environment.ExpandEnvironmentVariables(executable.Trim().Trim(""""c))

        If Not Path.IsPathRooted(executable) Then
            If executable.Contains(Path.DirectorySeparatorChar) OrElse executable.Contains(Path.AltDirectorySeparatorChar) Then
                executable = Path.Combine(Folder.Startup, executable)
            Else
                ' Prefer an executable placed next to StaxRip.exe; fall back to PATH otherwise.
                Dim startupExecutable = Path.Combine(Folder.Startup, executable)

                If File.Exists(startupExecutable) Then
                    executable = startupExecutable
                End If
            End If
        End If

        If Path.IsPathRooted(executable) OrElse
           executable.Contains(Path.DirectorySeparatorChar) OrElse
           executable.Contains(Path.AltDirectorySeparatorChar) Then

            If Not File.Exists(executable) Then
                Throw New ErrorAbortException("Av1an executable was not found", executable)
            End If
        End If

        Dim outputPath = encoder.OutputPath
        Dim outputDirectory = Path.GetDirectoryName(outputPath)

        If Not String.IsNullOrWhiteSpace(outputDirectory) Then
            Directory.CreateDirectory(outputDirectory)
        End If

        Dim tempPath = Path.Combine(p.TempDir, "av1an")
        Directory.CreateDirectory(tempPath)

        Dim resumeSession = s.Av1anResume AndAlso Directory.GetFileSystemEntries(tempPath).Length > 0
        Dim passCount = GetPassCount(encoder)
        Dim videoParams = GetVideoParameters(encoder)

        If s.Av1anTargetQualityEnabled Then
            ValidateTargetQualitySettings()
            videoParams = EnsureSvtCrfParameter(encoder, videoParams)
        End If

        Dim scriptInfo = p.Script.GetInfo()
        Dim sourceFps = If(scriptInfo.FrameRateDen > 0,
                           scriptInfo.FrameRateNum / CDbl(scriptInfo.FrameRateDen),
                           0)

        ' SVT-AV1-HDR can otherwise write the default 30 FPS into the IVF header
        ' for this input path. Pass the exact FrameServer rate so the chunk IVF
        ' files and Av1an's final IVF concatenation retain the source timing.
        If GetEncoderName(encoder) = "svt-av1" AndAlso
           scriptInfo.FrameRateNum > 0 AndAlso scriptInfo.FrameRateDen > 0 Then

            Dim hasSvtFpsNum = Regex.IsMatch(videoParams, "(?i)(?:^|\s)--fps-num(?:=|\s)")
            Dim hasSvtFpsDen = Regex.IsMatch(videoParams, "(?i)(?:^|\s)--fps-denom(?:=|\s)")

            If Not hasSvtFpsNum AndAlso Not hasSvtFpsDen Then
                videoParams += " --fps-num " +
                    scriptInfo.FrameRateNum.ToString(Globalization.CultureInfo.InvariantCulture) +
                    " --fps-denom " +
                    scriptInfo.FrameRateDen.ToString(Globalization.CultureInfo.InvariantCulture)
            End If
        End If

        If String.IsNullOrWhiteSpace(videoParams) Then
            Throw New ErrorAbortException(
                "Av1an encoder parameters are empty",
                "The selected profile did not produce command-line parameters for Av1an.")
        End If

        Dim arguments As New List(Of String) From {
            "-i", inputPath,
            "-o", outputPath,
            "-e", GetEncoderName(encoder),
            "-v", videoParams,
            "-p", passCount.ToString(Globalization.CultureInfo.InvariantCulture),
            "--workers", Math.Max(0, s.Av1anWorkers).ToString(Globalization.CultureInfo.InvariantCulture),
            "-c", If(String.Equals(encoder.OutputExt, "ivf", StringComparison.OrdinalIgnoreCase), "ivf", "ffmpeg"),
            "--temp", tempPath,
            "-y"
        }

        If s.Av1anTargetQualityEnabled Then
            arguments.Add("--target-metric")
            arguments.Add("vmaf")
            arguments.Add("--target-quality")
            arguments.Add(s.Av1anTargetQuality.Trim())
            arguments.Add("--probes")
            arguments.Add(s.Av1anTargetProbes.ToString(Globalization.CultureInfo.InvariantCulture))
            arguments.Add("--probing-rate")
            arguments.Add(s.Av1anTargetProbingRate.ToString(Globalization.CultureInfo.InvariantCulture))

            If Not String.IsNullOrWhiteSpace(s.Av1anTargetProbeResolution) Then
                arguments.Add("--probe-res")
                arguments.Add(s.Av1anTargetProbeResolution.Trim().ToLowerInvariant())
            End If
        End If

        ' StaxRip passes an already-generated VapourSynth script (.vpy).
        ' Legacy Av1an's -m option is only relevant when Av1an opens a video file itself.
        ' Passing it here triggers an unrelated plugin probe and can reject plugins loaded
        ' explicitly by the StaxRip script via core.std.LoadPlugin(...).

        If Not String.IsNullOrWhiteSpace(s.Av1anVspipeArgs) Then
            arguments.Add("--vspipe-args")
            arguments.Add(s.Av1anVspipeArgs.Trim())
        End If

        If s.Av1anNoDefaults Then arguments.Add("--no-defaults")
        If s.Av1anVerbose Then arguments.Add("--verbose")
        If s.Av1anKeepTemp OrElse s.Av1anResume Then arguments.Add("-k")

        If resumeSession Then
            arguments.Add("--resume")
        ElseIf s.Av1anResume Then
            Log.WriteLine("Av1an resume requested, but no previous session was found. Starting a new session.")
        End If

        Dim commandLine = String.Join(" ", arguments.Select(Function(value) QuoteArgument(value)))

        If Not String.IsNullOrWhiteSpace(s.Av1anExtraArgs) Then
            commandLine += " " + s.Av1anExtraArgs.Trim()
        End If

        Dim encoderPackage = GetEncoderPackage(encoder)
        Dim ffmpegPath = Package.ffmpeg.Path

        Log.WriteLine("Av1an encoder: " + GetEncoderName(encoder))
        Log.WriteLine("Av1an input: StaxRip VapourSynth script (.vpy)")
        Log.WriteLine("Av1an chunk method: omitted (source decoder is defined by the input script)")
        Log.WriteLine("Av1an FFmpeg: " + If(String.IsNullOrWhiteSpace(ffmpegPath), "PATH lookup", ffmpegPath))
        Log.WriteLine("Av1an source FPS: " + sourceFps.ToString("0.#########", Globalization.CultureInfo.InvariantCulture) +
                      " (" + scriptInfo.FrameRateNum.ToString() + "/" + scriptInfo.FrameRateDen.ToString() + ")")
        If GetEncoderName(encoder) = "svt-av1" Then
            Log.WriteLine("SVT-AV1 FPS parameters: " +
                          If(Regex.IsMatch(videoParams, "(?i)(?:^|\s)--fps-num(?:=|\s)") AndAlso
                             Regex.IsMatch(videoParams, "(?i)(?:^|\s)--fps-denom(?:=|\s)"),
                             "explicitly set", "inherited from Y4M/profile"))
        End If
        Log.WriteLine("Av1an output: " + outputPath)
        Log.WriteLine("Av1an temp: " + tempPath)
        Log.WriteLine("Av1an pass count: " + passCount.ToString())

        If s.Av1anTargetQualityEnabled Then
            Log.WriteLine("Av1an Target Quality: VMAF " + s.Av1anTargetQuality.Trim())
            Log.WriteLine("Av1an Target Quality probes: " +
                          s.Av1anTargetProbes.ToString() +
                          ", probing rate: " +
                          s.Av1anTargetProbingRate.ToString())
            If Not String.IsNullOrWhiteSpace(s.Av1anTargetProbeResolution) Then
                Log.WriteLine("Av1an Target Quality probe resolution: " + s.Av1anTargetProbeResolution.Trim())
            End If
            Log.WriteLine("Av1an SVT-AV1 per-scene CRF: " +
                          If(Regex.IsMatch(videoParams, "(?i)(?:^|\s)--crf(?:=|\s)"),
                             "explicitly set", "missing"))
        End If

        Using proc As New Proc()
            proc.Header = "Video encoding with Av1an (" + encoder.Name + ")"
            proc.File = executable
            proc.Arguments = commandLine
            proc.WorkingDirectory = p.TempDir
            proc.Encoding = Encoding.UTF8
            proc.Priority = s.EncoderProcessPriority
            proc.FrameCount = p.Script.GetFrameCount
            proc.OutputFiles = {outputPath}

            ' Av1an launches FFmpeg by name for pixel-format conversion (for example 8-bit
            ' VapourSynth input to its default 10-bit pipe). Keep the selected encoder first,
            ' then StaxRip's resolved FFmpeg package, so unrelated binaries cannot shadow either.
            Dim priorityPaths As New List(Of String)

            If encoderPackage IsNot Nothing Then
                priorityPaths.Add(encoderPackage.Directory)
            End If

            If Not String.IsNullOrWhiteSpace(ffmpegPath) AndAlso File.Exists(ffmpegPath) Then
                priorityPaths.Add(Path.GetDirectoryName(ffmpegPath))
            End If

            proc.PriorityPath = String.Join(";", priorityPaths)
            proc.Start()
        End Using
    End Sub

    Private Sub ValidateTargetQualitySettings()
        Dim target = If(s.Av1anTargetQuality, "").Trim()

        If target = "" Then
            Throw New ErrorAbortException(
                "Av1an Target Quality is not configured",
                "Enter a VMAF target score or range, for example 93-95.")
        End If

        Dim values = target.Split("-"c)
        Dim minScore As Double
        Dim maxScore As Double

        If values.Length = 1 Then
            If Not Double.TryParse(values(0).Trim(),
                                   Globalization.NumberStyles.Float,
                                   Globalization.CultureInfo.InvariantCulture,
                                   minScore) OrElse
               minScore < 0 OrElse minScore > 100 Then

                Throw New ErrorAbortException(
                    "Invalid VMAF target score",
                    "Use a score from 0 to 100, or a range such as 93-95.")
            End If
        ElseIf values.Length = 2 Then
            If Not Double.TryParse(values(0).Trim(),
                                   Globalization.NumberStyles.Float,
                                   Globalization.CultureInfo.InvariantCulture,
                                   minScore) OrElse
               Not Double.TryParse(values(1).Trim(),
                                   Globalization.NumberStyles.Float,
                                   Globalization.CultureInfo.InvariantCulture,
                                   maxScore) OrElse
               minScore < 0 OrElse maxScore > 100 OrElse minScore >= maxScore Then

                Throw New ErrorAbortException(
                    "Invalid VMAF target range",
                    "Use two scores from 0 to 100, with the first lower than the second, for example 93-95.")
            End If
        Else
            Throw New ErrorAbortException(
                "Invalid VMAF target range",
                "Use one score or a range with two values, for example 93-95.")
        End If

        If s.Av1anTargetProbes < 1 Then
            Throw New ErrorAbortException(
                "Invalid Target Quality probe count",
                "The number of probes must be at least 1. Four or more probes are recommended.")
        End If

        If s.Av1anTargetProbingRate < 1 OrElse s.Av1anTargetProbingRate > 4 Then
            Throw New ErrorAbortException(
                "Invalid Target Quality probing rate",
                "The probing rate must be from 1 to 4.")
        End If

        If Not String.IsNullOrWhiteSpace(s.Av1anTargetProbeResolution) Then
            Dim resolution = s.Av1anTargetProbeResolution.Trim().ToLowerInvariant().Split("x"c)
            Dim width As Integer
            Dim height As Integer

            If resolution.Length <> 2 OrElse
               Not Integer.TryParse(resolution(0), width) OrElse
               Not Integer.TryParse(resolution(1), height) OrElse
               width < 1 OrElse height < 1 Then

                Throw New ErrorAbortException(
                    "Invalid Target Quality probe resolution",
                    "Use the widthxheight format, for example 1920x1080.")
            End If
        End If

        If Regex.IsMatch(If(s.Av1anExtraArgs, ""),
                         "(?i)(?:^|\s)--(?:target-quality|target-metric|probes|probing-rate|probe-res)(?:=|\s|$)") Then
            Throw New ErrorAbortException(
                "Target Quality options are managed by StaxRip",
                "Remove --target-quality, --target-metric, --probes, --probing-rate and --probe-res from Additional Av1an arguments.")
        End If
    End Sub

    Private Function EnsureSvtCrfParameter(encoder As VideoEncoder, videoParams As String) As String
        If GetEncoderName(encoder) <> "svt-av1" Then
            Throw New ErrorAbortException(
                "Av1an Target Quality currently requires an SVT-AV1 profile",
                "Select one of the StaxRip SVT-AV1 encoder profiles, and use Quality (CRF) rate control.")
        End If

        Dim paramsProperty = encoder.GetType().GetProperty("Params")
        Dim paramsObject = If(paramsProperty Is Nothing, Nothing, paramsProperty.GetValue(encoder, Nothing))

        If paramsObject Is Nothing Then
            Throw New ErrorAbortException(
                "Cannot read SVT-AV1 encoder parameters",
                "The selected SVT-AV1 profile does not expose its parameter set to the Av1an adapter.")
        End If

        Dim rateControlProperty = paramsObject.GetType().GetProperty("RateControlMode")
        Dim rateControlObject = If(rateControlProperty Is Nothing, Nothing, rateControlProperty.GetValue(paramsObject, Nothing))
        Dim rateControlValueProperty = If(rateControlObject Is Nothing, Nothing, rateControlObject.GetType().GetProperty("Value"))

        If rateControlValueProperty Is Nothing OrElse
           Convert.ToInt32(rateControlValueProperty.GetValue(rateControlObject, Nothing),
                           Globalization.CultureInfo.InvariantCulture) <> 0 Then

            Throw New ErrorAbortException(
                "Av1an Target Quality requires CRF rate control",
                "Change the SVT-AV1 Rate Control Mode to Quality (CRF). Target Quality cannot be used with VBR or CBR.")
        End If

        If Regex.IsMatch(If(videoParams, ""), "(?i)(?:^|\s)--crf(?:=|\s)") Then
            Return videoParams
        End If

        Dim crfProperty = paramsObject.GetType().GetProperty("ConstantRateFactor")
        Dim crfObject = If(crfProperty Is Nothing, Nothing, crfProperty.GetValue(paramsObject, Nothing))

        If crfObject Is Nothing Then
            Throw New ErrorAbortException(
                "SVT-AV1 CRF parameter is unavailable",
                "The selected SVT-AV1 profile does not expose a Constant Rate Factor value.")
        End If

        Dim visibleProperty = crfObject.GetType().GetProperty("Visible")
        If visibleProperty IsNot Nothing AndAlso
           Not Convert.ToBoolean(visibleProperty.GetValue(crfObject, Nothing),
                                 Globalization.CultureInfo.InvariantCulture) Then

            Throw New ErrorAbortException(
                "SVT-AV1 CRF parameter is not active",
                "Select an SVT-AV1 profile configuration that uses CRF rather than fixed QP.")
        End If

        Dim crfValueProperty = crfObject.GetType().GetProperty("Value")
        If crfValueProperty Is Nothing Then
            Throw New ErrorAbortException(
                "SVT-AV1 CRF value is unavailable",
                "The selected profile does not expose its CRF value.")
        End If

        Dim crfValue = crfValueProperty.GetValue(crfObject, Nothing)
        Dim crfText = Convert.ToString(crfValue, Globalization.CultureInfo.InvariantCulture)

        If String.IsNullOrWhiteSpace(crfText) Then
            Throw New ErrorAbortException(
                "SVT-AV1 CRF value is empty",
                "Set a CRF value in the selected SVT-AV1 profile.")
        End If

        ' StaxRip omits a profile's default CRF from its normal command line.
        ' Av1an Target Quality needs that switch explicitly so it can replace it per chunk.
        Return (If(videoParams, "") + " --crf " + crfText).Trim()
    End Function

    Private Function GetPassCount(encoder As VideoEncoder) As Integer
        If TypeOf encoder Is x265Enc Then
            Dim mode = DirectCast(encoder, x265Enc).Params.Mode.Value

            If mode = CInt(x265RateMode.ThreePass) Then
                Throw New ErrorAbortException("Av1an pass mode is not supported", "Av1an supports up to two passes. Change the x265 profile from Three Pass to a one- or two-pass mode.")
            End If

            Return If(mode = CInt(x265RateMode.TwoPass), 2, 1)
        End If

        If TypeOf encoder Is x264Enc Then
            Dim mode = DirectCast(encoder, x264Enc).Params.Mode.Value

            If mode = CInt(x264RateMode.ThreePass) Then
                Throw New ErrorAbortException("Av1an pass mode is not supported", "Av1an supports up to two passes. Change the x264 profile from Three Pass to a one- or two-pass mode.")
            End If

            Return If(mode = CInt(x264RateMode.TwoPass), 2, 1)
        End If

        If TypeOf encoder Is AOMEnc Then
            Return If(DirectCast(encoder, AOMEnc).Params.Passes.Value = 1, 2, 1)
        End If

        If TypeOf encoder Is Rav1e Then
            Dim params = DirectCast(encoder, Rav1e).Params
            If params.Passes.Visible AndAlso params.Passes.Value = 1 Then Return 2
            Return 1
        End If

        If GetEncoderName(encoder) = "svt-av1" Then
            Dim paramsProperty = encoder.GetType().GetProperty("Params")
            Dim params = paramsProperty.GetValue(encoder, Nothing)
            Dim passesProperty = params.GetType().GetProperty("Passes")
            Dim passes = CInt(passesProperty.GetValue(params, Nothing))

            If passes > 2 Then
                Throw New ErrorAbortException("Av1an pass mode is not supported", "Av1an supports up to two passes. Change the SVT-AV1 profile to one or two passes.")
            End If

            Return Math.Max(1, passes)
        End If

        Return 1
    End Function

    Private Function GetVideoParameters(encoder As VideoEncoder) As String
        Dim value = Macro.Expand(encoder.GetCommandLine(False, False))

        If String.IsNullOrWhiteSpace(value) Then Return ""

        ' Av1an owns input, output, frame-range and multipass orchestration.
        ' Strip those arguments from StaxRip's regular single-process command line.
        Dim switches = "(?i)(?:^|\s)(?:--(?:frames|seek|skip|limit|pass|passes|stats|fpf|output|input|input-res|fps|first-pass|second-pass)(?:=|\s+)|-o\s+)(?:""[^""]*""|'[^']*'|[^\s]+)"
        value = Regex.Replace(value, switches, " ")
        ' Av1an's SVT wrapper owns progress output; avoid passing the profile's
        ' duplicate --progress switch to SvtAv1EncApp.
        value = Regex.Replace(value, "(?i)(?:^|\s)--progress(?:=|\s+)(?:""[^""]*""|'[^']*'|[^\s]+)", " ")
        value = Regex.Replace(value, "(?i)(?:^|\s)-y(?=\s|$)", " ")
        value = Regex.Replace(value, "(?:^|\s)-\s*$", " ")
        value = Regex.Replace(value, "\s+", " ").Trim()

        Return value
    End Function

    Private Function QuoteArgument(value As String) As String
        If value Is Nothing Then value = ""

        Dim result As New StringBuilder()
        result.Append(""""c)

        Dim backslashes As Integer

        For Each ch In value
            If ch = "\"c Then
                backslashes += 1
            ElseIf ch = """"c Then
                result.Append(New String("\"c, backslashes * 2 + 1))
                result.Append(ch)
                backslashes = 0
            Else
                If backslashes > 0 Then result.Append(New String("\"c, backslashes))
                result.Append(ch)
                backslashes = 0
            End If
        Next

        If backslashes > 0 Then result.Append(New String("\"c, backslashes * 2))
        result.Append(""""c)

        Return result.ToString()
    End Function
End Module
