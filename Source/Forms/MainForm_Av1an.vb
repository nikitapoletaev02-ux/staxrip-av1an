Imports System.Drawing
Imports System.Windows.Forms
Imports StaxRip.UI

Partial Public Class MainForm
    Private Av1anToggleButton As StaxRip.UI.ButtonLabel
    Private Av1anClickTimer As System.Windows.Forms.Timer
    Private Av1anClickPending As Boolean
    Private Av1anButtonStatusText As String = "Av1an: OFF"

    Private Sub InitializeAv1anControl()
        If Av1anToggleButton IsNot Nothing Then Return

        Av1anClickTimer = New System.Windows.Forms.Timer(components) With {
            .Interval = Math.Max(200, SystemInformation.DoubleClickTime)
        }
        AddHandler Av1anClickTimer.Tick, AddressOf Av1anClickTimer_Tick

        Av1anToggleButton = New StaxRip.UI.ButtonLabel With {
            .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
            .Name = "llAv1an",
            .TabStop = True,
            .Text = "Av1an: OFF",
            .TextAlign = ContentAlignment.MiddleRight,
            .Size = New Size(160, llMuxer.Height),
            .Location = New Point(Math.Max(0, llMuxer.Left - 166), llMuxer.Top),
            .Cursor = Cursors.Hand,
            .ClickAction = Nothing
        }

        AddHandler Av1anToggleButton.MouseClick, AddressOf Av1anToggleButton_MouseClick
        AddHandler lgbEncoder.Label.SizeChanged, AddressOf Av1anHeaderLayoutChanged
        AddHandler lgbEncoder.SizeChanged, AddressOf Av1anHeaderLayoutChanged
        AddHandler llMuxer.LocationChanged, AddressOf Av1anHeaderLayoutChanged
        AddHandler llMuxer.SizeChanged, AddressOf Av1anHeaderLayoutChanged

        lgbEncoder.Controls.Add(Av1anToggleButton)
        Av1anToggleButton.BringToFront()
        PositionAv1anButton()
        UpdateAv1anButton()
    End Sub

    Private Sub Av1anHeaderLayoutChanged(sender As Object, e As EventArgs)
        PositionAv1anButton()
    End Sub

    Private Sub PositionAv1anButton()
        If Av1anToggleButton Is Nothing OrElse
           lgbEncoder Is Nothing OrElse
           lgbEncoder.Label Is Nothing OrElse
           llMuxer Is Nothing Then
            Return
        End If

        ' The encoder caption is variable-length. Place Av1an in the free space
        ' between that caption and the Muxer link instead of using a fixed X offset.
        Dim leftLimit = lgbEncoder.Label.Right + 8
        Dim rightLimit = llMuxer.Left - 8
        Dim availableWidth = Math.Max(0, rightLimit - leftLimit)

        Av1anToggleButton.Visible = availableWidth >= 48
        If Not Av1anToggleButton.Visible Then Return

        Av1anToggleButton.Location = New Point(leftLimit, llMuxer.Top)
        Av1anToggleButton.Width = Math.Min(160, availableWidth)
        Av1anToggleButton.Height = llMuxer.Height
        Av1anToggleButton.Text = If(availableWidth < 112, "Av1an", Av1anButtonStatusText)
        Av1anToggleButton.BringToFront()
    End Sub

    Public Sub UpdateAv1anButton()
        If Av1anToggleButton Is Nothing Then Return

        If p Is Nothing OrElse p.VideoEncoder Is Nothing Then
            Av1anButtonStatusText = "Av1an: OFF"
            Av1anToggleButton.Text = Av1anButtonStatusText
            PositionAv1anButton()
            Return
        End If

        Dim isSupported = String.IsNullOrEmpty(Av1anIntegration.GetCompatibilityError(p.VideoEncoder))

        If p.UseAv1an AndAlso Not isSupported Then
            Av1anButtonStatusText = "Av1an: ON !"
        ElseIf Not isSupported Then
            Av1anButtonStatusText = "Av1an: N/A"
        ElseIf p.UseAv1an AndAlso
               s.Av1anTargetQualityEnabled AndAlso
               Av1anIntegration.GetEncoderName(p.VideoEncoder) = "svt-av1" Then

            Av1anButtonStatusText = "Av1an: ON (VMAF)"
        Else
            Av1anButtonStatusText = If(p.UseAv1an, "Av1an: ON", "Av1an: OFF")
        End If

        Av1anToggleButton.Text = Av1anButtonStatusText
        PositionAv1anButton()
    End Sub

    Private Sub Av1anToggleButton_MouseClick(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Left Then Return

        If e.Clicks >= 2 Then
            Av1anClickTimer.Stop()
            Av1anClickPending = False
            ShowAv1anSettingsDialog()
        Else
            Av1anClickPending = True
            Av1anClickTimer.Stop()
            Av1anClickTimer.Start()
        End If
    End Sub

    Private Sub Av1anClickTimer_Tick(sender As Object, e As EventArgs)
        Av1anClickTimer.Stop()

        If Av1anClickPending Then
            Av1anClickPending = False
            ToggleAv1an()
        End If
    End Sub

    Private Sub ShowAv1anSettingsDialog()
        Using form As New SimpleSettingsForm("Av1an Settings")
            form.ScaleClientSize(36, 28)

            Dim ui = form.SimpleUI
            ui.Store = s
            AddAv1anSettingsPage(ui)

            If form.ShowDialog(Me) = DialogResult.OK Then
                ui.Save()
                g.SaveSettings()
                UpdateAv1anButton()
            End If
        End Using
    End Sub

    Private Sub ToggleAv1an()
        If p Is Nothing OrElse p.VideoEncoder Is Nothing Then Return

        If Not p.UseAv1an Then
            Dim compatibilityError = Av1anIntegration.GetCompatibilityError(p.VideoEncoder)

            If Not String.IsNullOrEmpty(compatibilityError) Then
                MsgWarn("Av1an is not available for the selected encoder." + BR2 + compatibilityError)
                Return
            End If
        End If

        p.UseAv1an = Not p.UseAv1an
        UpdateAv1anButton()
    End Sub
End Class