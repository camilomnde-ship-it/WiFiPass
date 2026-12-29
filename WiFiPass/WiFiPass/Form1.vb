Imports System.IO

Public Class FrmWIFI

    Private Sub CMDLEAVE_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles CMDLEAVE.Click
        Application.Exit()
    End Sub

    Private Sub CMDSTART_Click(ByVal sender As System.Object, ByVal e As System.EventArgs) Handles CMDSTART.Click
        Dim scriptPath As String = FindBatchScriptPath()
        If String.IsNullOrEmpty(scriptPath) Then
            MessageBox.Show(
                "Could not find WiPass.bat in the application folder or on the Desktop.",
                "WiFiPass",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            )
            Return
        End If

        Try
            Dim startInfo As New ProcessStartInfo()
            startInfo.FileName = "cmd.exe"
            startInfo.Arguments = "/c """ & scriptPath & """"
            startInfo.UseShellExecute = True
            Process.Start(startInfo)
        Catch ex As Exception
            MessageBox.Show(
                "Failed to launch WiPass.bat: " & ex.Message,
                "WiFiPass",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            )
        End Try
    End Sub

    Private Function FindBatchScriptPath() As String
        Dim appDirCandidate As String = Path.Combine(Application.StartupPath, "WiPass.bat")
        If File.Exists(appDirCandidate) Then
            Return appDirCandidate
        End If

        Dim desktopCandidate As String = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "WiPass.bat"
        )
        If File.Exists(desktopCandidate) Then
            Return desktopCandidate
        End If

        Return Nothing
    End Function
End Class
