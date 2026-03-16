[assembly: MelonInfo(typeof(ResumePreviewer.Core), "ResumePreviewer", "1.0.0", "EtherSystem", null)]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace ResumePreviewer
{
    public class Core : MelonMod
    {
        private const string CloneName = "ResumePreviewer_Label";
        private static readonly Color LabelColor = new(0.75f, 0.75f, 0.75f, 1f);

        private Panel_MainMenu? _currentMainMenu;
        private Panel_Sandbox? _currentSandboxPanel;
        private UILabel? _resumeLabel;
        private bool _labelExists;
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
                if (_labelExists || _resumeLabel != null || _currentMainMenu != null || _currentSandboxPanel != null)
                    ResetState(true);

                return;
            }

            if (_currentMainMenu != mainMenu)
            {
                DestroyResumeLabel();

                _currentMainMenu = mainMenu;
                _currentSandboxPanel = null;
                _lastDisplayedText = string.Empty;
            }

            Panel_Sandbox? sandboxPanel = ResolveSandboxPanel(mainMenu);
            if (sandboxPanel == null || !sandboxPanel.gameObject.activeInHierarchy)
                return;

            if (_currentSandboxPanel != sandboxPanel)
            {
                DestroyResumeLabel();

                _currentSandboxPanel = sandboxPanel;
                _lastDisplayedText = string.Empty;
            }

            EnsureResumeLabel(sandboxPanel);
            RefreshSaveName();
        }

        private static Panel_Sandbox? ResolveSandboxPanel(Panel_MainMenu mainMenu)
        {
            return TryResolvePanelComponent(mainMenu.m_Sandbox) as Panel_Sandbox;
        }

        private void EnsureResumeLabel(Panel_Sandbox sandboxPanel)
        {
            if (_resumeLabel != null)
                return;

            Transform? grid = sandboxPanel.transform.Find("RootMenu/Menu/Left_Align/Grid");
            if (grid == null || grid.childCount <= 1)
                return;

            Transform item = grid.GetChild(1);
            UILabel? sourceLabel = GetChildLabel(item, "Label");
            if (sourceLabel == null)
                return;

            UILabel? targetLabel = item.Find(CloneName)?.GetComponent<UILabel>();
            bool createdNow = false;

            if (targetLabel == null)
            {
                GameObject clone = UnityEngine.Object.Instantiate(sourceLabel.gameObject, item);
                clone.name = CloneName;
                clone.SetActive(true);

                targetLabel = clone.GetComponent<UILabel>();
                if (targetLabel == null)
                    return;

                createdNow = true;
            }

            string baseText = (sourceLabel.text ?? string.Empty).Trim();
            float xOffset = Mathf.Max(95f, 5f + (baseText.Length * 11f));

            Transform targetTransform = targetLabel.transform;
            targetTransform.localScale = sourceLabel.transform.localScale;
            targetTransform.localPosition = sourceLabel.transform.localPosition + new Vector3(xOffset, 0f, 0f);

            targetLabel.text = string.Empty;
            targetLabel.fontSize = Mathf.Max(12, sourceLabel.fontSize - 10);
            targetLabel.width = 420;
            targetLabel.height = sourceLabel.height;
            targetLabel.overflowMethod = UILabel.Overflow.ShrinkContent;
            targetLabel.alignment = NGUIText.Alignment.Left;
            targetLabel.pivot = UIWidget.Pivot.Left;
            targetLabel.depth = sourceLabel.depth + 1;
            targetLabel.supportEncoding = true;
            targetLabel.color = LabelColor;
            targetLabel.fontStyle = FontStyle.Italic;

            _resumeLabel = targetLabel;

            if (createdNow)
            {
                _labelExists = true;
                LoggerInstance.Msg($"{CloneName} created.");
            }
        }

        private static UILabel? GetChildLabel(Transform parent, string childName)
        {
            return parent.Find(childName)?.GetComponent<UILabel>();
        }

        private void RefreshSaveName()
        {
            if (_resumeLabel == null)
                return;

            string saveName = GetResumeSaveName();
            string displayText = string.IsNullOrWhiteSpace(saveName) ? string.Empty : $"→ {saveName}";

            if (_lastDisplayedText == displayText)
                return;

            _resumeLabel.text = displayText;
            _lastDisplayedText = displayText;

            if (!string.IsNullOrEmpty(displayText))
                LoggerInstance.Msg($"{CloneName} displays: '{displayText}'");
        }

        private static string GetResumeSaveName()
        {
            SaveSlotInfo? slot = FindMostRecentLoadableSlot();
            if (slot == null)
                return string.Empty;

            if (!string.IsNullOrWhiteSpace(slot.m_UserDefinedName))
                return slot.m_UserDefinedName;

            if (string.IsNullOrWhiteSpace(slot.m_SaveSlotName))
                return string.Empty;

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
                    if (SaveGameSlots.SlotsAreLoading(slotType))
                        continue;

                    var slots = SaveGameSlots.GetSortedSaveSlotsForEpisodes(slotType);
                    if (slots == null)
                        continue;

                    for (int i = 0; i < slots.Count; i++)
                    {
                        SaveSlotInfo? candidate = slots[i];
                        if (candidate == null || !candidate.CanBeLoaded() || !candidate.ShowInLoadScreen())
                            continue;

                        if (best == null || candidate.m_Timestamp > best.m_Timestamp)
                            best = candidate;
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
                if (panelReference is Component component)
                    return component;

                Type type = panelReference.GetType();

                foreach (string memberName in new[] { "m_Panel", "Panel", "Value", "value" })
                {
                    PropertyInfo? prop = type.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (prop?.GetValue(panelReference) is Component propComponent)
                        return propComponent;

                    FieldInfo? field = type.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field?.GetValue(panelReference) is Component fieldComponent)
                        return fieldComponent;
                }

                foreach (string methodName in new[] { "GetPanel", "Resolve", "GetValue" })
                {
                    MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (method == null || method.GetParameters().Length != 0)
                        continue;

                    if (method.Invoke(panelReference, null) is Component methodComponent)
                        return methodComponent;
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"[ResumePreviewer] Failed to resolve panel reference: {e}");
            }

            return null;
        }

        private void DestroyResumeLabel()
        {
            if (!_labelExists && _resumeLabel == null)
                return;

            LoggerInstance.Msg($"{CloneName} destroyed.");

            if (_resumeLabel != null)
                UnityEngine.Object.Destroy(_resumeLabel.gameObject);

            _resumeLabel = null;
            _labelExists = false;
        }

        private void ResetState(bool destroyLabel)
        {
            if (destroyLabel)
                DestroyResumeLabel();

            _currentMainMenu = null;
            _currentSandboxPanel = null;
            _lastDisplayedText = string.Empty;
        }
    }
}