[assembly: MelonInfo(typeof(ResumePreviewer.Core), "ResumePreviewer", "1.1.0", "EtherSystem", null)]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace ResumePreviewer
{
    public class Core : MelonMod
    {
        private Panel_MainMenu? _currentMainMenu;
        private Panel_Sandbox? _currentSandboxPanel;
        private UILabel? _resumeLabel;
        private string _baseResumeText = string.Empty;
        private string _lastDisplayedText = string.Empty;

        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("Sees into your future..");
        }

        public override void OnUpdate()
        {
            Panel_MainMenu? mainMenu = InterfaceManager.GetPanel<Panel_MainMenu>();
            if (mainMenu == null || !mainMenu.isActiveAndEnabled)
            {
                ResetState(true);
                return;
            }

            if (_currentMainMenu != mainMenu)
            {
                ResetSandboxState(true);
                _currentMainMenu = mainMenu;
            }

            Panel_Sandbox? sandboxPanel = ResolveSandboxPanel(mainMenu);
            if (sandboxPanel == null || !sandboxPanel.gameObject.activeInHierarchy)
            {
                ResetSandboxState(true);
                return;
            }

            if (_currentSandboxPanel != sandboxPanel)
            {
                ResetSandboxState(true);
                _currentSandboxPanel = sandboxPanel;
            }

            EnsureResumeLabel(sandboxPanel);
            RefreshSaveName();
        }

        private void ResetSandboxState(bool restoreLabel)
        {
            if (restoreLabel) RestoreResumeLabel();

            _currentSandboxPanel = null;
            _resumeLabel = null;
            _baseResumeText = string.Empty;
            _lastDisplayedText = string.Empty;
        }

        private static Panel_Sandbox? ResolveSandboxPanel(Panel_MainMenu mainMenu)
        {
            return TryResolvePanelComponent(mainMenu.m_Sandbox) as Panel_Sandbox;
        }

        private void EnsureResumeLabel(Panel_Sandbox sandboxPanel)
        {
            Transform? grid = sandboxPanel.transform.Find("RootMenu/Menu/Left_Align/Grid");
            if (grid == null || grid.childCount <= 1) return;

            Transform item = grid.GetChild(1);
            UILabel? sourceLabel = GetChildLabel(item, "Label");
            if (sourceLabel == null) return;

            if (_resumeLabel != sourceLabel)
            {
                RestoreResumeLabel();

                _resumeLabel = sourceLabel;
                _baseResumeText = (sourceLabel.text ?? string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(_baseResumeText)) _baseResumeText = "Resume";
                return;
            }

            string currentText = (_resumeLabel.text ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(currentText) && currentText != _lastDisplayedText) _baseResumeText = currentText;
        }

        private static UILabel? GetChildLabel(Transform parent, string childName)
        {
            return parent.Find(childName)?.GetComponent<UILabel>();
        }

        private void RefreshSaveName()
        {
            if (_resumeLabel == null) return;

            string baseText = string.IsNullOrWhiteSpace(_baseResumeText) ? "Resume" : _baseResumeText;
            string saveName = GetResumeSaveName();
            string displayText = string.IsNullOrWhiteSpace(saveName) ? baseText : $"{baseText} ({saveName})";
            string currentText = (_resumeLabel.text ?? string.Empty).Trim();

            if (currentText == displayText)
            {
                _lastDisplayedText = displayText;
                return;
            }

            _resumeLabel.text = displayText;
            _lastDisplayedText = displayText;

            LoggerInstance.Msg($"Resume button displays: '{displayText}'");
        }

        private static string GetResumeSaveName()
        {
            SaveSlotInfo? slot = FindMostRecentLoadableSlot();
            if (slot == null) return string.Empty;
            if (!string.IsNullOrWhiteSpace(slot.m_UserDefinedName)) return slot.m_UserDefinedName;
            if (string.IsNullOrWhiteSpace(slot.m_SaveSlotName)) return string.Empty;
            string userDefined = SaveGameSlots.GetUserDefinedSlotName(slot.m_SaveSlotName);
            return !string.IsNullOrWhiteSpace(userDefined) ? userDefined : slot.m_SaveSlotName;
        }

        private static SaveSlotInfo? FindMostRecentLoadableSlot()
        {
            SaveSlotInfo? best = null;

            foreach (SaveSlotType slotType in Enum.GetValues<SaveSlotType>())
            {
                try
                {
                    if (SaveGameSlots.SlotsAreLoading(slotType)) continue;

                    var slots = SaveGameSlots.GetSortedSaveSlotsForEpisodes(slotType);
                    if (slots == null) continue;

                    for (int i = 0; i < slots.Count; i++)
                    {
                        SaveSlotInfo? candidate = slots[i];
                        if (candidate == null || !candidate.CanBeLoaded() || !candidate.ShowInLoadScreen()) continue;

                        if (best == null || candidate.m_Timestamp > best.m_Timestamp) best = candidate;
                    }
                }
                catch (Exception e)
                {
                    MelonLogger.Warning($"[ResumePreviewer] Failed to inspect save slots for type '{slotType}': {e}");
                }
            }

            return best;
        }

        private static Component? TryResolvePanelComponent(object panelReference)
        {
            try
            {
                if (panelReference is Component component) return component;

                Type type = panelReference.GetType();

                foreach (string memberName in new[] { "m_Panel", "Panel", "Value", "value" })
                {
                    PropertyInfo? prop = type.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (prop?.GetValue(panelReference) is Component propComponent) return propComponent;

                    FieldInfo? field = type.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field?.GetValue(panelReference) is Component fieldComponent) return fieldComponent;
                }

                foreach (string methodName in new[] { "GetPanel", "Resolve", "GetValue" })
                {
                    MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (method == null || method.GetParameters().Length != 0) continue;

                    if (method.Invoke(panelReference, null) is Component methodComponent) return methodComponent;
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"[ResumePreviewer] Failed to resolve panel reference: {e}");
            }

            return null;
        }

        private void RestoreResumeLabel()
        {
            if (_resumeLabel != null && !string.IsNullOrWhiteSpace(_baseResumeText)) _resumeLabel.text = _baseResumeText;
        }

        private void ResetState(bool restoreLabel)
        {
            ResetSandboxState(restoreLabel);
            _currentMainMenu = null;
        }
    }
}