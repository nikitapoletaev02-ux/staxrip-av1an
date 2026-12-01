Imports System.Drawing
Imports System.Windows.Forms

Partial Public Class MainForm
    Private Av1anToggleButton As StaxRip.UI.ButtonLabel

    Private Sub InitializeAv1anControl()
        If Av1anToggleButton IsNot Nothing Then Return

        Av1anToggleButton = New StaxRip.UI.ButtonLabel With {
            .Anchor = AnchorStyles.Top Or AnchorStyles.Right,
            .Name = "llAv1an",
            .TabStop = True,
            .Text = "Av1an: OFF",
            .TextAlign = ContentAlignment.MiddleRight,
            .Size = New Size(160, llMuxer.Height),
            .Location = New Point(Math.Max(0, llMuxer.Left - 166), llMuxer.Top),
            .Cursor = Cursors.Hand,
            .ClickAction = Sub() ToggleAv1an()
        }

        lgbEncoder.Controls.Add(Av1anToggleButton)
        Av1anToggleButton.BringToFront()
        UpdateAv1anButton()
    End Sub

    Public Sub UpdateAv1anButton()
        If Av1anToggleButton Is Nothing Then Return

        If p Is Nothing OrElse p.VideoEncoder Is Nothing Then
            Av1anToggleButton.Text = "Av1an: OFF"
            Return
        End If

        Dim isSupported = String.IsNullOrEmpty(Av1anIntegration.GetCompatibilityError(p.VideoEncoder))

        If p.UseAv1an AndAlso Not isSupported Then
            Av1anToggleButton.Text = "Av1an: ON !"
        ElseIf Not isSupported Then
            Av1anToggleButton.Text = "Av1an: N/A"
        ElseIf p.UseAv1an AndAlso
               s.Av1anTargetQualityEnabled AndAlso
               Av1anIntegration.GetEncoderName(p.VideoEncoder) = "svt-av1" Then

            Av1anToggleButton.Text = "Av1an: ON (VMAF)"
        Else
            Av1anToggleButton.Text = If(p.UseAv1an, "Av1an: ON", "Av1an: OFF")
        End If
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
