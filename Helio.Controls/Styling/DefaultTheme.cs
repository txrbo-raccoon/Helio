namespace Helio.Controls.Styling;

internal static class DefaultTheme
{
    public const string Css = """
        :root {
            --background: #FFFFFF;
            --surface: #FFFFFF;
            --control: #E1E1E1;
            --control-hover: #E5F1FB;
            --control-pressed: #CCE4F7;
            --border: #ADADAD;
            --input-border: #7A7A7A;
            --strong-border: #333333;
            --popup-border: #A0A0A0;
            --accent: #0078D7;
            --text: #000000;
            --disabled-text: #808080;
            --selected-text: #FFFFFF;
            --inactive-selection: #D9D9D9;
            --menu: #F5F5F5;
            --highlight: #CCE4F7;
            --scroll-track: #E6E6E6;
            --scroll-thumb: #AAAAAA;
            --error: #C42B1C;
            --error-text: #FFFFFF;
        }

        @media (prefers-color-scheme: dark) {
            :root {
                --background: #202020;
                --surface: #2B2B2B;
                --control: #3A3A3A;
                --control-hover: #474747;
                --control-pressed: #555555;
                --border: #5C5C5C;
                --input-border: #707070;
                --strong-border: #A0A0A0;
                --popup-border: #5C5C5C;
                --accent: #4CA2E8;
                --text: #F0F0F0;
                --disabled-text: #7A7A7A;
                --selected-text: #FFFFFF;
                --inactive-selection: #404040;
                --menu: #2B2B2B;
                --highlight: #34506A;
                --scroll-track: #2B2B2B;
                --scroll-thumb: #5C5C5C;
                --error: #FF99A4;
                --error-text: #000000;
            }
        }

        Window { background-color: var(--background); error-color: var(--error); error-text-color: var(--error-text); }

        Label { color: var(--text); }

        Button { background-color: var(--control); border-color: var(--border); color: var(--text); }
        Button:hover { background-color: var(--control-hover); }
        Button:pressed { background-color: var(--control-pressed); }
        Button:default, Button:focused { border-color: var(--accent); }

        CheckBox { color: var(--text); box-color: var(--surface); border-color: var(--strong-border); check-color: var(--accent); }
        CheckBox:hover, CheckBox:focused { border-color: var(--accent); }

        TextBox, ComboBox { background-color: var(--surface); border-color: var(--input-border); color: var(--text); }
        TextBox { selection-color: var(--highlight); placeholder-color: var(--disabled-text); }
        TextBox:focused, ComboBox:focused { border-color: var(--accent); }

        ListControl {
            background-color: var(--surface);
            border-color: var(--input-border);
            color: var(--text);
            selection-color: var(--inactive-selection);
            selected-text-color: var(--text);
            row-hover-color: var(--control-hover);
        }
        ListControl:focused { border-color: var(--accent); selection-color: var(--accent); selected-text-color: var(--selected-text); }

        DataGrid {
            background-color: var(--surface);
            border-color: var(--input-border);
            color: var(--text);
            selection-color: var(--inactive-selection);
            selected-text-color: var(--text);
            header-color: var(--control);
            grid-line-color: var(--scroll-track);
        }
        DataGrid:focused { border-color: var(--accent); selection-color: var(--accent); selected-text-color: var(--selected-text); }

        ListControl, ScrollPanel, DataGrid { scrollbar-track-color: var(--scroll-track); scrollbar-thumb-color: var(--scroll-thumb); }

        MenuBar { background-color: var(--menu); color: var(--text); highlight-color: var(--highlight); disabled-text-color: var(--disabled-text); }
        MenuPopup {
            background-color: var(--surface);
            border-color: var(--popup-border);
            color: var(--text);
            highlight-color: var(--highlight);
            disabled-text-color: var(--disabled-text);
        }

        MessageBox { background-color: var(--surface); border-color: var(--popup-border); }

        RadioButton { color: var(--text); box-color: var(--surface); border-color: var(--strong-border); check-color: var(--accent); }
        RadioButton:hover, RadioButton:focused { border-color: var(--accent); }

        Slider { track-color: var(--control); fill-color: var(--accent); thumb-color: var(--surface); border-color: var(--input-border); }
        Slider:hover, Slider:focused { border-color: var(--accent); }

        ProgressBar { background-color: var(--control); fill-color: var(--accent); border-color: var(--border); }

        Throbber { fill-color: var(--accent); }

        Expander { color: var(--text); header-color: var(--control); border-color: var(--border); }
        Expander:hover { header-color: var(--control-hover); }
        Expander:pressed { header-color: var(--control-pressed); }
        Expander:focused { border-color: var(--accent); }

        NumericUpDown, DatePicker { button-color: var(--control); }

        MonthCalendar {
            background-color: var(--surface);
            border-color: var(--popup-border);
            color: var(--text);
            selection-color: var(--accent);
            selected-text-color: var(--selected-text);
            highlight-color: var(--highlight);
            disabled-text-color: var(--disabled-text);
        }
        MonthCalendar:focused { border-color: var(--accent); }

        GroupBox { color: var(--text); border-color: var(--border); }

        TabControl { color: var(--text); tab-color: var(--control); selected-tab-color: var(--surface); selected-tab-text-color: var(--accent); border-color: var(--border); }
        TabPage { background-color: var(--surface); }

        Splitter:hover, Splitter:pressed { background-color: var(--border); }
        /* the container itself is only hovered over its bar: the panels cover the rest */
        SplitContainer:hover, SplitContainer:pressed { splitter-color: var(--border); }

        ImageView { border-color: var(--border); color: var(--disabled-text); }

        *:disabled { color: var(--disabled-text); }

        TextBox:invalid, ComboBox:invalid { border-color: var(--error); }

        Chart {
            background-color: var(--surface);
            border-color: var(--border);
            color: var(--text);
            series-color: var(--accent);
            grid-line-color: var(--scroll-track);
        }

        Window { tool-tip-color: var(--menu); tool-tip-border-color: var(--popup-border); tool-tip-text-color: var(--text); }
        Window { toast-color: var(--text); toast-text-color: var(--background); }

        OnScreenKeyboard {
            background-color: var(--menu);
            key-color: var(--surface);
            highlight-color: var(--control-pressed);
            border-color: var(--border);
            color: var(--text);
        }

        /* touch screens (Window.TouchMode): larger text and rows */
        @media (pointer: coarse) {
            * { font-size: 18; }
            ListControl { row-height: 40; }
            DataGrid { row-height: 40; header-height: 40; }
            Expander { header-height: 40; }
            Window { toast-font-size: 18; }
        }
        """;
}
