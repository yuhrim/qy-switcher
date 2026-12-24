using System;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using QYSwitcher.Core;

namespace QYSwitcher.Services
{
    /// <summary>
    /// Converts the whole text of the focused text field through UI Automation.
    /// Works with controls that expose ValuePattern (Win32 Edit, address bars, many custom controls)
    /// or TextPattern (edit-like controls without a writable value). Must be called from an MTA thread:
    /// a slow provider call on the hook thread would stall keyboard input for every application.
    /// </summary>
    internal static class FieldTextService
    {
        /// <summary>Longer texts are left to the last-word conversion: retyping them would freeze the field.</summary>
        public const int MaxTextLength = 4000;
        private const int RestoreAttempts = 6;
        private const int RestoreDelayMs = 40;

        /// <summary>
        /// Reads the focused field's whole text and, when it converts, replaces it in place.
        /// Returns true when the field was handled (including "nothing to convert"): the caller must not
        /// fall back to last-word replacement. Returns false when the focused control is not a text field
        /// this service can read or write, or when UIA calls fail.
        /// </summary>
        public static bool TryConvert(IntPtr foregroundHwnd, int processId, out TargetLanguage language, out Action restore)
        {
            language = TargetLanguage.None;
            restore = null;

            AutomationElement focused = null;
            ValuePattern valuePattern = null;
            TextPattern textPattern = null;
            TextPattern caretPattern = null;
            string key;
            try
            {
                focused = FindFocusedField(foregroundHwnd, processId);
                if (focused == null) return false;

                // A password, disabled or read-only field is handled (left untouched): falling back to
                // Backspace and retyping keys would act on a field the user cannot read or edit.
                AutomationElement.AutomationElementInformation info = focused.Current;
                if (info.IsPassword || !info.IsEnabled) return true;

                key = ControlKey(focused, foregroundHwnd);

                object pattern;
                if (focused.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
                {
                    valuePattern = (ValuePattern)pattern;
                    if (valuePattern.Current.IsReadOnly) return true;

                    object caretObject;
                    if (focused.TryGetCurrentPattern(TextPattern.Pattern, out caretObject))
                        caretPattern = (TextPattern)caretObject;
                }
                else if (focused.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
                {
                    textPattern = (TextPattern)pattern;
                }
                else
                {
                    return false;
                }
            }
            catch (Exception)
            {
                // ElementNotAvailable, UnauthorizedAccess, COM errors, a provider that hangs and times out:
                // treat any UIA failure as "cannot handle this field".
                return false;
            }

            if (valuePattern != null)
            {
                string value;
                try
                {
                    value = valuePattern.Current.Value ?? string.Empty;
                }
                catch (Exception)
                {
                    return false;
                }

                if (value.Length > MaxTextLength) return false;

                // Setting a value usually moves the caret (browser inputs to the end): remember the selection.
                CaretRange? valueSelection = caretPattern == null ? null : ReadSelection(caretPattern);

                ConversionResult converted = WholeTextConverter.Convert(key, value);
                if (!converted.Changed)
                {
                    WholeTextConverter.Forget(key, value);
                    return true;
                }

                // Re-check right before writing: the user may have typed or moved focus while the provider
                // answered. Handling stops here (no key fallback) rather than overwrite the newer text.
                try
                {
                    if (NativeMethods.GetForegroundWindow() != foregroundHwnd) return true;
                    if (!focused.Equals(AutomationElement.FocusedElement)) return true;
                    if (!string.Equals(valuePattern.Current.Value ?? string.Empty, value, StringComparison.Ordinal)) return true;
                    valuePattern.SetValue(converted.Text);
                }
                catch (Exception)
                {
                    return true;
                }

                if (valueSelection.HasValue)
                {
                    TextPattern pattern = caretPattern;
                    ValuePattern valueField = valuePattern;
                    string newText = converted.Text;
                    CaretRange target = valueSelection.Value;
                    restore = () => CaretRestoreLoop.Run(target,
                        () => ReadSelection(pattern),
                        range => RestoreSelection(pattern, range, newText.Length),
                        () => NativeMethods.GetForegroundWindow() == foregroundHwnd &&
                              string.Equals(valueField.Current.Value ?? string.Empty, newText, StringComparison.Ordinal),
                        RestoreAttempts, RestoreDelayMs, Thread.Sleep);
                }

                WholeTextConverter.Remember(key, value, converted);
                language = converted.Language;
                return true;
            }

            string text;
            TextPatternRange range;
            try
            {
                range = textPattern.DocumentRange;
                text = range.GetText(MaxTextLength + 1);
            }
            catch (Exception)
            {
                return false;
            }

            if (text.Length > MaxTextLength) return false;

            ConversionResult textResult = WholeTextConverter.Convert(key, text);
            if (!textResult.Changed)
            {
                WholeTextConverter.Forget(key, text);
                return true;
            }

            // Keys go to whatever has keyboard focus: if the user switched windows or fields while the
            // provider was answering, do not type anywhere.
            try
            {
                if (NativeMethods.GetForegroundWindow() != foregroundHwnd) return true;
                if (!focused.Equals(AutomationElement.FocusedElement)) return true;
                if (!string.Equals(range.GetText(MaxTextLength + 1), text, StringComparison.Ordinal)) return true;
            }
            catch (Exception)
            {
                return true;
            }

            CaretRange? selection = ReadSelection(textPattern);

            // The control has no writable value, so select its whole text and type over the selection.
            try
            {
                range.Select();
            }
            catch (Exception)
            {
                return false;
            }

            try
            {
                InputSender.WithModifiersLifted(() => InputSender.SendUnicodeText(textResult.Text));
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            if (selection.HasValue)
            {
                TextPattern pattern = textPattern;
                string newText = textResult.Text;
                CaretRange target = selection.Value;

                // The typed characters reach the application asynchronously: give them time to land, or the
                // restore would set the caret into the middle of the typing.
                for (int i = 0; i < 10; i++)
                {
                    try
                    {
                        if (string.Equals(pattern.DocumentRange.GetText(newText.Length + 1), newText, StringComparison.Ordinal)) break;
                    }
                    catch (Exception)
                    {
                        break;
                    }
                    Thread.Sleep(20);
                }

                restore = () => CaretRestoreLoop.Run(target,
                    () => ReadSelection(pattern),
                    range => RestoreSelection(pattern, range, newText.Length),
                    () => NativeMethods.GetForegroundWindow() == foregroundHwnd &&
                          string.Equals(pattern.DocumentRange.GetText(newText.Length + 1), newText, StringComparison.Ordinal),
                    RestoreAttempts, RestoreDelayMs, Thread.Sleep);
            }

            WholeTextConverter.Remember(key, text, textResult);
            language = textResult.Language;
            return true;
        }

        /// <summary>
        /// The current selection's offsets inside the document; null when the provider cannot tell.
        /// The offsets come from the length of the text before each endpoint rather than from
        /// CompareEndpoints, whose distance providers are not always required to report exactly.
        /// </summary>
        private static CaretRange? ReadSelection(TextPattern textPattern)
        {
            try
            {
                TextPatternRange document = textPattern.DocumentRange;
                TextPatternRange[] current = textPattern.GetSelection();
                if (current == null || current.Length == 0) return null;
                int start = OffsetIn(document, current[0], TextPatternRangeEndpoint.Start);
                int end = OffsetIn(document, current[0], TextPatternRangeEndpoint.End);
                return CaretRange.Normalize(new CaretRange(start, end));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static int OffsetIn(TextPatternRange document, TextPatternRange point, TextPatternRangeEndpoint endpoint)
        {
            TextPatternRange prefix = document.Clone();
            prefix.MoveEndpointByRange(TextPatternRangeEndpoint.End, point, endpoint);
            return prefix.GetText(MaxTextLength + 1).Length;
        }

        /// <summary>
        /// Puts the selection (caret) back at the same offsets of the replacement text. The range is grown
        /// from the document start: moving an endpoint past the other one carries the other one along, which
        /// gives a collapsed range at the caret, and keeps the range valid after every step.
        /// </summary>
        private static void RestoreSelection(TextPattern textPattern, CaretRange selection, int textLength)
        {
            try
            {
                CaretRange clamped = CaretRange.Clamp(selection.Start, selection.End, textLength);
                TextPatternRange caret = textPattern.DocumentRange.Clone();
                int documentLength = caret.GetText(MaxTextLength + 1).Length;
                if (documentLength > clamped.End)
                    caret.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, -(documentLength - clamped.End));
                if (clamped.Start > 0)
                    caret.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, clamped.Start);
                caret.Select();
            }
            catch (Exception)
            {
                // A provider that does not support selection changes leaves the caret where it put it.
            }
        }

        /// <summary>
        /// Identity of the focused control for the toggle memory: its runtime id (per control, not per window,
        /// so two fields of one window keep separate records), or its native handle when there is no runtime id.
        /// </summary>
        private static string ControlKey(AutomationElement focused, IntPtr foregroundHwnd)
        {
            try
            {
                int[] runtimeId = focused.GetRuntimeId();
                if (runtimeId != null && runtimeId.Length > 0)
                    return "uia:" + focused.Current.ProcessId + ":" + string.Join(".", runtimeId);
            }
            catch (Exception)
            {
            }

            try
            {
                int nativeWindow = focused.Current.NativeWindowHandle;
                if (nativeWindow != 0) return "uia:hwnd:" + nativeWindow;
            }
            catch (Exception)
            {
            }

            return "uia:fg:" + foregroundHwnd.ToInt64();
        }

        /// <summary>The focused element, only when it is an editable text field of the foreground window.</summary>
        private static AutomationElement FindFocusedField(IntPtr foregroundHwnd, int processId)
        {
            AutomationElement focused = AutomationElement.FocusedElement;
            if (focused == null) return null;

            AutomationElement.AutomationElementInformation info = focused.Current;
            if (info.ProcessId != processId) return null;
            // Only Edit controls: a Document with TextPattern can be the whole page of a browser or a viewer,
            // and converting it would select and retype content the user never meant to edit.
            if (info.ControlType != ControlType.Edit) return null;

            int nativeWindow = info.NativeWindowHandle;
            if (nativeWindow != 0 &&
                NativeMethods.GetAncestor(new IntPtr(nativeWindow), NativeMethods.GA_ROOT) != foregroundHwnd)
                return null;

            return focused;
        }
    }
}
