Imports System.Drawing
Imports System.Windows.Forms
Imports StaxRip.UI

Partial Public Class MainForm
    Private Av1anToggleButton As StaxRip.UI.ButtonLabel
    Private Av1anMenu As StaxRip.UI.ContextMenuStripEx
    Private Av1anButtonStatusText As String = "Av1an: OFF"

    Private Sub InitializeAv1anControl()
        If Av1anToggleButton IsNot Nothing Then Return

        Av1anMenu = New StaxRip.UI.ContextMenuStripEx(components)

        Av1anToggleButton = New StaxRip.UI.ButtonLabel With {
            .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
            .Name = "llAv1an",
            .TabStop = True,
            .Text = "Av1an",
            .TextAlign = ContentAlignment.MiddleCenter,
            .Size = New Size(76, llMuxer.Height),
            .Location = New Point(Math.Max(0, llMuxer.Left - 82), llMuxer.Top),
            .Cursor = Cursors.Hand,
            .ClickAction = AddressOf ShowAv1anMenu
        }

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

        Av1anToggleButton.Visible = availableWidth >= 52
        If Not Av1anToggleButton.Visible Then Return

        Av1anToggleButton.Location = New Point(leftLimit, llMuxer.Top)
        Av1anToggleButton.Width = Math.Min(76, availableWidth)
        Av1anToggleButton.Height = llMuxer.Height
        Av1anToggleButton.Text = "Av1an"
        Av1anToggleButton.BringToFront()
    End Sub

    Public Sub UpdateAv1anButton()
        If Av1anToggleButton Is Nothing Then Return

        If p Is Nothing OrElse p.VideoEncoder Is Nothing Then
            Av1anButtonStatusText = "Av1an: OFF"
            Av1anToggleButton.Text = "Av1an"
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

        Av1anToggleButton.Text = "Av1an"
        PositionAv1anButton()
    End Sub

    Private Sub ShowAv1anMenu()
        If Av1anMenu Is Nothing OrElse Av1anToggleButton Is Nothing Then Return

        Av1anMenu.Items.ClearAndDisplose()

        ' Keep the heading compact and stable. The current state is shown on the
        ' first menu row; the second row opens all Av1an options.
        Dim statusText = Av1anButtonStatusText
        Dim toggleItem = Av1anMenu.Add(statusText, AddressOf ToggleAv1an)
        toggleItem.CheckOnClick = False

        Av1anMenu.Add("Settings...", AddressOf ShowAv1anSettingsDialog)
        Av1anMenu.Show(Av1anToggleButton, 0, Av1anToggleButton.Height)
    End Sub

    Private Sub ShowAv1anSettingsDialog()
        Using form As New SimpleSettingsForm("Av1an Settings")
            form.ScaleClientSize(36, 28)

            Dim ui = form.SimpleUI
            ui.Store = s
            AddAv1anSettingsPage(ui)
            ui.ShowPage(ui.Pages(0))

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