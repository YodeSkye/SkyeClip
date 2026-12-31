
Imports System.ComponentModel.Design.ObjectSelectorEditor
Imports System.IO
Imports System.Media
Imports System.Runtime.InteropServices
Imports Microsoft.Web.WebView2.Core
Imports Skye.UI

Friend Class TrayAppContext
    Inherits ApplicationContext

    ' Declarations
    Private ReadOnly winWatcher As MessageWindow
    Private ReadOnly NIClipboard As NotifyIcon
    Private ReadOnly Watcher As ClipboardWatcher
    Private ReadOnly clipboardTimer As System.Windows.Forms.Timer
    Private ReadOnly commonActions As New List(Of CommonAction) From {
        New CommonAction With {
            .Text = "Clear Clipboard",
            .Handler = AddressOf OnClearClipboard_MouseDown,
            .Image = My.Resources.IconApp.ToBitmap
        },
        New CommonAction With {
            .Text = "Profile",
            .Handler = AddressOf OnProfile_MouseDown,
            .Image = My.Resources.ImageProfiles16
        },
        New CommonAction With {
            .Text = "Scratch Pad",
            .Handler = AddressOf OnScratchPad_MouseDown,
            .Image = My.Resources.imageScratchPad16
        },
        New CommonAction With {
            .Text = "Clip Explorer",
            .Handler = AddressOf OnClipExplorer_MouseDown,
            .Image = My.Resources.ImageClipExplorer16
        },
        New CommonAction With {
            .Text = "App View",
            .Handler = AddressOf OnAppView_MouseDown,
            .Image = My.Resources.ImageSettings16
        }}
    Friend repo As ClipRepository
    Private ReadOnly ClipCM As New ContextMenuStrip()
    Private ReadOnly ClipCMSendToProfile As New ContextMenuStrip()
    Private ReadOnly CMISendToProfile As New ToolStripMenuItem("Send To Profile", My.Resources.ImageProfiles16) With {
        .DropDown = ClipCMSendToProfile
    }
    Private ClipCMCurrentClipId As Integer
    Private ReadOnly uiInvoker As New Control ' for cross-thread invokes
    Friend Event ProfileChanged As EventHandler
    Private lastProcessedContentClipId As Integer = -1 ' Used to prevent re-processing the same clip for content rules when it becomes the active clip again

    ' Blink Notification
    Private ReadOnly blinkTimer As Timer
    Private Const MaxBlinks As Integer = 8 ' 6 toggles = 3 full blinks
    Private blinkState As Boolean
    Private blinkCount As Integer

    ' Filters
    Private suppressClose As Boolean = False
    Private lastToastTime As DateTime = DateTime.MinValue
    Private ReadOnly toastCooldownMs As Integer = 100
    Private lastHash As String = Nothing
    Private lastLength As Integer = -1
    Private lastClipTime As DateTime = DateTime.MinValue
    Private Const duplicateThresholdMs As Integer = 5000
    Private lastClearTime As DateTime = DateTime.MinValue
    Private Const clearSuppressionMs As Integer = 300

    ' Constructor
    Friend Sub New()

        Dim ih = uiInvoker.Handle ' force handle creation for cross-thread invokes

        ' Hidden window to receive system messages
        winWatcher = New MessageWindow()
        Dim h = winWatcher.Handle ' ensures WndProc is active

        ' Show ChangeLog if new version
        If App.GetSimpleVersion() <> ChangeLogLastVersionShown Then
            ChangeLogLastVersionShown = App.GetSimpleVersion()
            App.Settings.Save()
            App.ShowChangeLog()
        End If

        ' Instantiate repository once, pointing to your database file
        repo = New ClipRepository()

        ' Tray icon setup
        NIClipboard = New NotifyIcon With {
            .Visible = True,
            .Text = App.GetAppTitle}
        SetAppIcon()

        ' Blink Timer for Notifications
        blinkTimer = New Timer With {.Interval = 250} ' milliseconds per toggle
        AddHandler blinkTimer.Tick, AddressOf BlinkTimer_Tick

        ' Initial UI Update (LiveClipboardPreview, menu build, but no notifications)
        UpdateUI(False)

        ' Clipboard debounce & stabilization timer
        clipboardTimer = New Timer With {.Interval = 30}
        AddHandler clipboardTimer.Tick, AddressOf OnClipboardStabilized

        ' Clipboard watcher
        Watcher = New ClipboardWatcher()
        App.AppHandle = Watcher.Handle
        AddHandler Watcher.ClipboardChanged, AddressOf OnClipboardChanged

        ' Clip Context Menu
        ClipCM.Renderer = New SkyeMenuRenderer()
        ClipCM.Font = App.MenuFont
        AddHandler ClipCM.Opening, AddressOf OnClipCMOpening
        ClipCMSendToProfile.Renderer = New SkyeMenuRenderer
        ClipCMSendToProfile.Font = App.MenuFont
        Dim cmi As ToolStripMenuItem
        cmi = New ToolStripMenuItem("Preview", My.Resources.IconApp.ToBitmap, AddressOf OnClipCMPreviewClick) With {.Name = "Preview"}
        ClipCM.Items.Add(cmi)
        ClipCM.Items.Add(New ToolStripSeparator())
        cmi = New ToolStripMenuItem("Pin", My.Resources.ImagePin16, AddressOf OnClipCMPinned) With {.Name = "Pinned"}
        ClipCM.Items.Add(cmi)
        cmi = New ToolStripMenuItem("Favorite", My.Resources.ImageFavorites16, AddressOf OnClipCMFavorite) With {.Name = "Favorite"}
        ClipCM.Items.Add(cmi)
        ClipCM.Items.Add("View Clip", My.Resources.imageClipViewer16, AddressOf OnClipCMViewClip)
        BuildSendToProfileMenu()
        ClipCM.Items.Add(CMISendToProfile)
        ClipCM.Items.Add("Send To Scratch Pad", My.Resources.imageScratchPad16, AddressOf OnCLipCMScratchPad)
        ClipCM.Items.Add("Save To File", My.Resources.ImageSave16, AddressOf OnCLipCMSaveAs)
        cmi = New ToolStripMenuItem("Open Source App", Nothing, AddressOf OnCLipCMOpenSourceApp) With {.Name = "OpenSourceApp"}
        ClipCM.Items.Add(cmi)
        ClipCM.Items.Add(New ToolStripSeparator())
        ClipCM.Items.Add("Delete", My.Resources.ImageClearRemoveDelete16, AddressOf OnClipCMDelete)

    End Sub
    Friend Sub RunOnUI(action As Action)
        If uiInvoker.IsHandleCreated Then
            uiInvoker.BeginInvoke(action)
        Else
            ' Fallback: force handle and then invoke
            uiInvoker.CreateControl()
            uiInvoker.BeginInvoke(action)
        End If
    End Sub
    Protected Overrides Sub ExitThreadCore()
        ' Stop background timers
        If blinkTimer IsNot Nothing Then
            blinkTimer.Stop()
            RemoveHandler blinkTimer.Tick, AddressOf BlinkTimer_Tick
            blinkTimer.Dispose()
        End If

        If clipboardTimer IsNot Nothing Then
            clipboardTimer.Stop()
            RemoveHandler clipboardTimer.Tick, AddressOf OnClipboardStabilized
            clipboardTimer.Dispose()
        End If

        ' Detach clipboard watcher handlers
        If Watcher IsNot Nothing Then
            RemoveHandler Watcher.ClipboardChanged, AddressOf OnClipboardChanged
            Watcher.Dispose()
        End If

        ' Remove Tray Icon to prevent ghost icons in system tray
        If NIClipboard IsNot Nothing Then
            NIClipboard.Visible = False
            NIClipboard.Icon = Nothing
            NIClipboard.Dispose()
        End If

        ' Dispose native message window and control invoker
        If winWatcher IsNot Nothing Then
            winWatcher.Close()
            winWatcher.Dispose()
        End If

        uiInvoker?.Dispose()

        ' Remove theme listener
        RemoveHandler Skye.UI.ThemeManager.ThemeChanged, AddressOf OnThemeChanged

        MyBase.ExitThreadCore()
    End Sub

    ' Handlers
    Private Sub OnClipboardChanged()
        If App.SuppressNextClipboardEvent Then
            App.SuppressNextClipboardEvent = False
            UpdateUI()
            Return
        End If

        clipboardTimer.Stop()
        clipboardTimer.Start()

    End Sub
    Private Sub OnClipboardStabilized(sender As Object, e As EventArgs)
        clipboardTimer.Stop()

        'Debug.Print("=== STABILIZED === " & DateTime.Now.ToString("HH:mm:ss.fff"))

        ' Filtering
        Dim now = DateTime.Now
        Dim signatureBytes = GetClipboardSignature()
        If ShouldIgnoreClip(signatureBytes, now) Then Return

        If Context.BlockCapture Then
            UpdateUI(False)
            Return
        End If

        ' Database
        repo.SaveClip()

        RunContentRulesForNewClip()

        UpdateUI()

    End Sub
    Private Sub OnClipSelected(sender As Object, e As MouseEventArgs)
        Dim item = TryCast(sender, ToolStripMenuItem)
        If item Is Nothing OrElse item.Tag Is Nothing Then Exit Sub

        Select Case e.Button
            Case MouseButtons.Left
                Dim clipID As Integer
                If Not Integer.TryParse(item.Tag.ToString(), clipID) Then Exit Sub
                Dim isShiftHeld As Boolean = (Control.ModifierKeys And Keys.Shift) = Keys.Shift
                repo.RestoreClip(clipID, isShiftHeld)
                BuildMenu()
            Case MouseButtons.Right
                If Integer.TryParse(item.Tag.ToString(), ClipCMCurrentClipId) Then
                    ClipCM.Items("Preview").Text = item.Text
                    Dim pinItem = DirectCast(ClipCM.Items("Pinned"), ToolStripMenuItem)
                    Dim clickedClipItem = TryCast(sender, MenuBuilder.ClipMenuItem)
                    If clickedClipItem IsNot Nothing Then
                        pinItem.Text = If(clickedClipItem.IsPinned, "Unpin", "Pin")
                    End If
                    Dim favItem = DirectCast(ClipCM.Items("Favorite"), ToolStripMenuItem)
                    favItem.Checked = item.Checked
                    If favItem.Checked Then
                        favItem.Text = "Unfavorite"
                    Else
                        favItem.Text = "Favorite"
                    End If
                    If App.Settings.ShowOpenSourceApp Then
                        Dim clip = repo.GetClipById(ClipCMCurrentClipId)
                        Dim openItem = DirectCast(ClipCM.Items("OpenSourceApp"), ToolStripMenuItem)
                        openItem.Visible = True
                        If App.IsLegitimateSourceApp(clip.SourceAppPath) AndAlso clip.SourceAppIcon IsNot Nothing Then
                            openItem.Enabled = True
                            Using ms As New MemoryStream(clip.SourceAppIcon)
                                openItem.Image = Image.FromStream(ms)
                            End Using
                            openItem.Tag = clip.SourceAppPath
                        Else
                            openItem.Enabled = False
                            openItem.Image = Nothing
                        End If
                    Else
                        Dim openItem = DirectCast(ClipCM.Items("OpenSourceApp"), ToolStripMenuItem)
                        openItem.Visible = False
                    End If
                    ClipCM.Show(Cursor.Position)
                End If
        End Select

    End Sub
    Private Sub OnMenuClosing(sender As Object, e As ToolStripDropDownClosingEventArgs)
        'Debug.WriteLine(suppressClose.ToString & " - " & e.CloseReason.ToString)
        If suppressClose AndAlso e.CloseReason = ToolStripDropDownCloseReason.AppClicked Then
            e.Cancel = True
        End If
        App.HideClipViewer()
        suppressClose = False
    End Sub
    Private Sub OnMenuKeyDown(sender As Object, e As KeyEventArgs)
        If e.KeyCode = App.Settings.HotKeys.TogglePin Then
            Dim cms = DirectCast(sender, ContextMenuStrip)
            Dim pos = cms.PointToClient(Cursor.Position)
            Dim item As ToolStripItem = cms.GetItemAt(pos)
            Dim hovered As ToolStripMenuItem = TryCast(item, ToolStripMenuItem)
            If hovered IsNot Nothing AndAlso hovered.Tag IsNot Nothing Then
                Dim clipID As Integer
                If Integer.TryParse(hovered.Tag.ToString(), clipID) Then
                    repo.TogglePinned(clipID)
                    Dim loc = CMTray.Location
                    CMTray.Close()
                    RefreshMenu()
                    CMTray.Show(loc)
                End If
            End If
        ElseIf e.KeyCode = App.Settings.HotKeys.ToggleFavorite Then
            Dim cms = DirectCast(sender, ContextMenuStrip)
            Dim pos = cms.PointToClient(Cursor.Position)
            Dim item As ToolStripItem = cms.GetItemAt(pos)
            Dim hovered As ToolStripMenuItem = TryCast(item, ToolStripMenuItem)
            If hovered IsNot Nothing AndAlso hovered.Tag IsNot Nothing Then
                Dim clipID As Integer
                If Integer.TryParse(hovered.Tag.ToString(), clipID) Then
                    repo.ToggleFavorite(clipID)
                    Dim newState = Not hovered.Checked
                    hovered.Checked = newState
                    UpdateFavoriteItemCheckedState(App.CMTray, clipID, newState)
                    RefreshFavoritesMenu(App.CMTray, repo, AddressOf OnClipSelected, AddressOf OnMenuKeyDown)
                End If
            End If
        ElseIf e.KeyCode = App.Settings.HotKeys.ShowViewer Then
            e.SuppressKeyPress = True
            suppressClose = True
            Dim cms = DirectCast(sender, ContextMenuStrip)
            App.HideClipViewer()
            Dim pos = cms.PointToClient(Cursor.Position)
            Dim item = cms.GetItemAt(pos)
            If TypeOf item Is ToolStripMenuItem AndAlso item.Tag IsNot Nothing Then
                Dim hovered As ToolStripMenuItem = DirectCast(item, ToolStripMenuItem)
                Dim clipID As Integer
                If Integer.TryParse(hovered.Tag.ToString(), clipID) Then
                    App.ShowClipViewer(clipID, App.CMTray.Bounds, hovered, False)
                End If
            End If
        ElseIf e.KeyCode = App.Settings.HotKeys.ShowScratchPad Then
            Dim cms = DirectCast(sender, ContextMenuStrip)
            Dim pos = cms.PointToClient(Cursor.Position)
            Dim item = cms.GetItemAt(pos)
            If TypeOf item Is ToolStripMenuItem AndAlso item.Tag IsNot Nothing Then
                Dim hovered As ToolStripMenuItem = DirectCast(item, ToolStripMenuItem)
                Dim clipID As Integer
                If Integer.TryParse(hovered.Tag.ToString(), clipID) Then
                    App.ShowScratchPad(clipID)
                End If
            End If
        ElseIf HotKeyMatches(e, App.Settings.HotKeys.DevTools) Then
            App.ShowDevTools()
        End If
    End Sub
    Private Sub OnClearClipboard_MouseDown(sender As Object, e As MouseEventArgs)
        Select Case e.Button
            Case MouseButtons.Left
                Clipboard.Clear()
                App.CBLivePreview = App.BuildLiveClipboardPreview()
                RefreshMenu()
            Case MouseButtons.Right
        End Select
    End Sub
    Private Sub OnProfile_MouseDown(sender As Object, e As MouseEventArgs)
        Select Case e.Button
            Case MouseButtons.Left
                Dim cmi As ToolStripMenuItem = DirectCast(sender, ToolStripMenuItem)
                Dim newprofileID As Integer = CInt(cmi.Tag)
                If Not App.Settings.CurrentProfileID = newprofileID Then
                    If App.FrmScratchPad IsNot Nothing Then App.FrmScratchPad?.SaveScratchPad()
                    App.Settings.CurrentProfileID = newprofileID
                    If App.FrmScratchPad Is Nothing Then App.LoadScratchPadText()
                    RaiseEvent ProfileChanged(Me, EventArgs.Empty)
                    BuildSendToProfileMenu()
                End If
            Case MouseButtons.Right
        End Select
    End Sub
    Private Sub OnScratchPad_MouseDown(sender As Object, e As MouseEventArgs)
        Select Case e.Button
            Case MouseButtons.Left
                App.ShowScratchPad(-1)
            Case MouseButtons.Right
        End Select
    End Sub
    Private Sub OnClipExplorer_MouseDown(sender As Object, e As MouseEventArgs)
        Select Case e.Button
            Case MouseButtons.Left
                App.ShowClipExplorer()
            Case MouseButtons.Right
        End Select
    End Sub
    Private Sub OnAppView_MouseDown(sender As Object, e As MouseEventArgs)
        Select Case e.Button
            Case MouseButtons.Left
                Dim screenPos As Point = Cursor.Position
                App.ShowAppView()
            Case MouseButtons.Right
                Dim screenPos As Point = Cursor.Position
                App.ShowAppView()
        End Select
    End Sub
    Private Sub OnClipCMOpening(sender As Object, e As EventArgs)
        If App.Settings.UseProfiles Then
            If App.Settings.Profiles.Count <= 1 Then
                CMISendToProfile.Visible = False
            Else
                CMISendToProfile.Visible = True
            End If
        Else
            CMISendToProfile.Visible = False
        End If
    End Sub
    Private Sub OnClipCMPreviewClick(sender As Object, e As EventArgs)
        repo.RestoreClip(ClipCMCurrentClipId)
        RefreshMenu()
    End Sub
    Private Sub OnClipCMPinned(sender As Object, e As EventArgs)
        repo.TogglePinned(ClipCMCurrentClipId)
        RefreshMenu()
    End Sub
    Private Sub OnClipCMFavorite(sender As Object, e As EventArgs)
        repo.ToggleFavorite(ClipCMCurrentClipId)
        RefreshMenu()
    End Sub
    Private Sub OnClipCMViewClip(sender As Object, e As EventArgs)
        App.HideClipViewer()
        App.ShowClipViewer(ClipCMCurrentClipId, ClipCM.Bounds, DirectCast(ClipCM.Items(2), ToolStripMenuItem), True)
    End Sub
    Private Sub OnCLipCMSendToProfile(sender As Object, e As EventArgs)
        Dim item = DirectCast(sender, ToolStripMenuItem)
        Dim profileID = CInt(item.Tag)
        'Debug.Print("Send Clip " & ClipCMCurrentClipId.ToString() & " to Profile ID " & profileID.ToString())
        repo.MoveClipToProfile(ClipCMCurrentClipId, profileID)
        RefreshMenu()
        ShowToast("Clip sent to " & App.Settings.GetProfileName(profileID) & ".")
    End Sub
    Private Sub OnCLipCMScratchPad(sender As Object, e As EventArgs)
        App.ShowScratchPad(ClipCMCurrentClipId)
    End Sub
    Private Sub OnCLipCMSaveAs(sender As Object, e As EventArgs)
        App.SaveClipToFile(ClipCMCurrentClipId)
    End Sub
    Private Sub OnCLipCMOpenSourceApp(sender As Object, e As EventArgs)
        Dim item = DirectCast(sender, ToolStripMenuItem)
        Dim exePath = TryCast(item.Tag, String)
        If String.IsNullOrWhiteSpace(exePath) Then Exit Sub
        Try
            Process.Start(exePath)
        Catch
            Skye.Common.Log.Write("Unable to Open the Source Application: " & exePath)
        End Try
    End Sub
    Private Sub OnClipCMDelete(sender As Object, e As EventArgs)
        repo.DeleteClip(ClipCMCurrentClipId)
        RefreshMenu()
    End Sub
    Private Sub BlinkTimer_Tick(sender As Object, e As EventArgs)
        blinkState = Not blinkState

        If blinkState Then
            NIClipboard.Icon = My.Resources.IconAppNotify
        Else
            NIClipboard.Icon = App.BuildProfiledTrayIcon(My.Resources.IconApp, Skye.UI.ThemeManager.CurrentTheme.TextFore)
        End If

        blinkCount += 1
        If blinkCount >= MaxBlinks Then
            StopBlink()
        End If
    End Sub
    Friend Sub OnThemeChanged(sender As Object, e As EventArgs)
        Skye.UI.ThemeManager.ApplyThemeToAllOpenForms()
    End Sub

    ' Methods
    Private Sub BuildMenu()
        App.CMTray = MenuBuilder.BuildMenu(repo, commonActions, AddressOf OnClipSelected, AddressOf OnMenuKeyDown)
        Dim renderer = New Skye.UI.SkyeMenuRenderer With {
            .OverlayCallback = AddressOf MenuBuilder.ProvideClipBadge
        }
        App.CMTray.Renderer = renderer
        NIClipboard.ContextMenuStrip = App.CMTray
        AddHandler NIClipboard.ContextMenuStrip.KeyDown, AddressOf OnMenuKeyDown
        AddHandler NIClipboard.ContextMenuStrip.Closing, AddressOf OnMenuClosing
    End Sub
    Private Sub RunContentRulesForNewClip()
        Dim newId = Context.Clip.LastClipID
        If newId <= 0 OrElse newId = lastProcessedContentClipId Then Exit Sub

        ' Load clip metadata
        Dim clip = repo.GetClipById(newId)
        If clip Is Nothing Then Exit Sub

        ' Load formats
        Dim formats = repo.GetClipFormats(newId)

        ' Load searchable text
        Dim text = repo.GetSearchableText(newId, App.TextSearchMode.AllText)

        ' Apply rules
        For Each rule In Rules.OfType(Of IContentRule)
            rule.Apply(clip, formats, text, repo)
        Next

        lastProcessedContentClipId = newId
    End Sub
    Friend Sub RefreshMenu()
        BuildMenu()
    End Sub
    Friend Sub UpdateUI(Optional notify As Boolean = True)

        ' Build preview
        App.CBLivePreview = App.BuildLiveClipboardPreview()

        ' Menu
        BuildMenu()

        ' Notifications
        If notify Then
            If App.Settings.BlinkOnNewClip Then StartBlink()
            If App.Settings.NotifyOnNewClip Then
                Dim now2 = DateTime.Now
                If (now2 - lastToastTime).TotalMilliseconds > toastCooldownMs Then
                    lastToastTime = now2
                    ShowToast(App.CBLivePreview)
                End If
            End If
        End If

        ' Tray text
        'NIClipboard.Text = App.GetAppTitle & vbCrLf & App.CBLivePreview
        NIClipboard.Text = GetAppTitle() & If(App.Settings.UseProfiles, " (" & App.Settings.GetProfileName(App.Settings.CurrentProfileID) & ")", String.Empty) & vbCrLf & App.CBLivePreview

    End Sub
    Friend Shared Sub RefreshFavoritesMenu(menu As ContextMenuStrip, repo As ClipRepository, clickHandler As MouseEventHandler, keyHandler As KeyEventHandler)
        Dim favorites = repo.GetFavoriteClips(App.Settings.MaxClips)

        ' Find the anchor separator before Common Actions
        Dim anchorIndex As Integer = menu.Items.IndexOfKey("CommonActionsSeparator")
        If anchorIndex = -1 Then Exit Sub

        ' Find existing Favorites menu (if any)
        Dim favMenu = menu.Items.
        OfType(Of ToolStripMenuItem)().
        FirstOrDefault(Function(i) i.Name = "FavoritesMenu")

        ' If no favorites exist, remove the menu if present
        If favorites.Count = 0 Then
            If favMenu IsNot Nothing Then
                ' ⭐ CLOSE THE DROPDOWN IF IT IS OPEN (this prevents the lingering ghost menu)
                If favMenu.DropDown.Visible Then
                    favMenu.DropDown.Close()
                End If
                ' Remove the separator above it too
                Dim favIndex = menu.Items.IndexOf(favMenu)
                If favIndex > 0 AndAlso TypeOf menu.Items(favIndex - 1) Is ToolStripSeparator Then
                    menu.Items.RemoveAt(favIndex - 1)
                End If
                menu.Items.Remove(favMenu)
            End If
            Exit Sub
        End If

        ' If favorites exist but menu doesn't, create it
        If favMenu Is Nothing Then
            favMenu = MenuBuilder.BuildFavoritesMenu(repo, clickHandler, keyHandler)
            favMenu.Name = "FavoritesMenu"
            ' Insert separator + menu before Common Actions
            menu.Items.Insert(anchorIndex, favMenu)
            menu.Items.Insert(anchorIndex, New ToolStripSeparator())
            Exit Sub
        End If

        ' Otherwise refresh the existing dropdown
        Dim newFavMenu = MenuBuilder.BuildFavoritesMenu(repo, clickHandler, keyHandler)

        favMenu.DropDown.Items.Clear()
        For Each src As ToolStripMenuItem In newFavMenu.DropDown.Items
            Dim clone As New ToolStripMenuItem(src.Text) With {
                .Tag = src.Tag,
                .Checked = src.Checked,
                .Image = src.Image}
            AddHandler clone.MouseDown, clickHandler
            favMenu.DropDown.Items.Add(clone)
        Next
    End Sub
    Friend Shared Sub UpdateFavoriteItemCheckedState(menu As ContextMenuStrip, clipID As Integer, isFavorite As Boolean)
        For Each item As ToolStripItem In menu.Items
            Dim mi = TryCast(item, ToolStripMenuItem)
            If mi IsNot Nothing AndAlso mi.Tag IsNot Nothing Then
                Dim id As Integer
                If Integer.TryParse(mi.Tag.ToString(), id) AndAlso id = clipID Then
                    mi.Checked = isFavorite
                    Exit Sub
                End If
            End If
        Next
    End Sub
    Friend Sub BuildSendToProfileMenu()
        ClipCMSendToProfile.Items.Clear()
        If App.Settings.UseProfiles Then
            For Each profile In App.Settings.Profiles
                If Not profile.ID = App.Settings.CurrentProfileID Then
                    Dim item As New ToolStripMenuItem(profile.Name) With {
                        .Tag = profile.ID,
                        .Image = My.Resources.ImageProfiles16
                    }
                    AddHandler item.Click, AddressOf OnCLipCMSendToProfile
                    ClipCMSendToProfile.Items.Add(item)
                End If
            Next
        End If
    End Sub
    Friend Sub RaiseProfileChangedEvent()
        RaiseEvent ProfileChanged(Me, EventArgs.Empty)
    End Sub
    Friend Sub ShowToast(message As String)
        Debug.Print("Sound On: " & App.Settings.PlaySoundWithNotify.ToString())
        App.Tray.RunOnUI(Sub()
                             Dim t As New Skye.UI.ToastOptions With {
                                    .Title = App.GetAppTitle,
                                    .Message = message,
                                    .Icon = My.Resources.IconApp,
                                    .BackColor = Skye.UI.ThemeManager.CurrentTheme.BackColor,
                                    .BorderColor = Skye.UI.ThemeManager.CurrentTheme.BorderColor,
                                    .ForeColor = Skye.UI.ThemeManager.CurrentTheme.ForeColor,
                                    .Duration = 6000,
                                    .PlaySound = App.Settings.PlaySoundWithNotify
                                }
                             Skye.UI.Toast.ShowToast(t)
                         End Sub)
    End Sub
    Friend Sub SetAppIcon()
        If App.Settings.UseProfiles Then
            NIClipboard.Icon = App.BuildProfiledTrayIcon(My.Resources.IconApp, Skye.UI.ThemeManager.CurrentTheme.TextFore)
        Else
            NIClipboard.Icon = My.Resources.IconApp
        End If
    End Sub
    Private Shared Function HotKeyMatches(e As KeyEventArgs, hotkey As Keys) As Boolean
        Dim mods = hotkey And Keys.Modifiers
        Dim key = hotkey And Not Keys.Modifiers
        Return e.Modifiers = mods AndAlso e.KeyCode = key
    End Function
    Private Shared Function GetClipboardSignature() As Byte()

        ' FILE DROP
        Dim hasFiles = App.TryClipboard(Function() Clipboard.ContainsFileDropList())
        If hasFiles Then
            Dim files = App.TryClipboard(Function() Clipboard.GetFileDropList())
            If files IsNot Nothing Then
                Dim fileList As String = String.Join("|", files.Cast(Of String)())
                Return Text.Encoding.UTF8.GetBytes(fileList)
            End If
        End If

        ' IMAGE
        Dim hasImg = App.TryClipboard(Function() Clipboard.ContainsImage())
        If hasImg Then
            Dim img = App.TryClipboard(Function() Clipboard.GetImage())
            If img IsNot Nothing Then
                Using ms As New MemoryStream()
                    img.Save(ms, Imaging.ImageFormat.Png)
                    Return ms.ToArray()
                End Using
            End If
        End If

        ' TEXT
        Dim hasText = App.TryClipboard(Function() Clipboard.ContainsText())
        If hasText Then
            Dim txt = App.TryClipboard(Function() Clipboard.GetText())
            If txt IsNot Nothing Then
                Return Text.Encoding.UTF8.GetBytes(txt)
            End If
        End If

        Return Nothing
    End Function
    Private Function ShouldIgnoreClip(signatureBytes As Byte(), now As DateTime) As Boolean

        ' Empty clipboard filter
        If signatureBytes Is Nothing OrElse signatureBytes.Length = 0 Then
            'Debug.Print("CLIPFILTER --> Empty clipboard detected")
            'App.WriteToLog("CLIPFILTER --> Empty clipboard detected")

            Dim dt = (now - lastClearTime).TotalMilliseconds

            ' Empty clipboard is a real event unless it happens right after a clear
            If dt < clearSuppressionMs Then
                'Debug.Print("CLIPFILTER --> SUPPRESSED: empty clipboard")
                'App.WriteToLog($"CLIPFILTER --> SUPPRESSED: empty clipboard (dt={dt}ms)")
                Return True   ' suppress noise clears
            End If

            ' Accept empty clipboard as a real event
            lastHash = ""
            lastLength = 0
            lastClipTime = now
            lastClearTime = now

            'Debug.Print("CLIPFILTER --> ACCEPTED: empty clipboard")
            'App.WriteToLog("CLIPFILTER --> ACCEPTED: empty clipboard")
            Return False
        End If

        ' Post-clear suppression
        Dim dtClear = (now - lastClearTime).TotalMilliseconds
        If dtClear < clearSuppressionMs Then
            'Debug.Print("CLIPFILTER --> SUPPRESSED: post-clear window")
            'App.WriteToLog($"CLIPFILTER --> SUPPRESSED: post-clear window (dt={dtClear}ms)")
            Return True
        End If

        ' Hash duplicate suppression
        Dim newHash = ComputeHash(signatureBytes)
        If newHash = lastHash Then
            Dim dtDup = (now - lastClipTime).TotalMilliseconds
            If dtDup < duplicateThresholdMs Then
                'Debug.Print("CLIPFILTER --> SUPPRESSED: duplicate")
                'App.WriteToLog($"CLIPFILTER --> SUPPRESSED: duplicate (dt={dtDup}ms)")
                Return True
            End If
        End If

        ' Accept this clip → update state
        lastHash = newHash
        lastLength = signatureBytes.Length
        lastClipTime = now

        'Debug.Print("CLIPFILTER --> ACCEPTED: clip (len={signatureBytes.Length})")
        'App.WriteToLog($"CLIPFILTER --> ACCEPTED: clip (len={signatureBytes.Length})")
        Return False
    End Function
    Private Shared Function ComputeHash(data As Byte()) As String
        Dim hash = Security.Cryptography.SHA256.HashData(data)
        Return Convert.ToBase64String(hash)
    End Function
    Private Sub StartBlink()
        blinkCount = 0
        blinkState = False
        blinkTimer.Start()
    End Sub
    Private Sub StopBlink()
        blinkTimer.Stop()
        SetAppIcon()
    End Sub

    Public Class MessageWindow
        Inherits Form

        Protected Overrides Sub WndProc(ByRef m As Message)

            If m.Msg = Skye.WinAPI.WM_SETTINGCHANGE Then
                Dim param As String = Marshal.PtrToStringUni(m.LParam)
                If param = "ImmersiveColorSet" Then
                    If App.Settings.ThemeAuto Then
                        Skye.UI.ThemeManager.SetTheme(App.DetectWindowsTheme())
                    End If
                End If
            End If

            MyBase.WndProc(m)
        End Sub
        Protected Overrides Sub OnLoad(e As EventArgs)
            MyBase.OnLoad(e)
            Me.Visible = False
            Me.ShowInTaskbar = False
            Me.Opacity = 0
        End Sub

    End Class


End Class
