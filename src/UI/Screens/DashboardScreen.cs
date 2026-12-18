using System;
using System.Collections.Generic;
using XAgent.Core;

namespace XAgent.UI
{
    public sealed class DashboardScreen : Screen
    {
        private int _agents;
        private int _enabled;
        private int _disabled;
        private int _managed;
        private int _backups;
        private string _latestBackup = "none";
        private List<string> _warnings = new List<string>();
        private int _overviewTop;
        private int _overviewBottom;
        private int _overviewSplit;

        public override string Title { get { return "Dashboard"; } }

        public override void OnEnter(App app)
        {
            Refresh(app);
        }

        private void Refresh(App app)
        {
            List<AgentRecord> records = app.Repo.Discover();
            _agents = records.Count;
            _enabled = 0;
            _disabled = 0;
            _managed = 0;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].EffectiveDisabled) _disabled++;
                else _enabled++;
                if (records[i].Managed) _managed++;
            }

            List<BackupEntry> backups = app.Backups.List();
            _backups = backups.Count;
            _latestBackup = backups.Count > 0 ? TextUtil.Clock(backups[0].CreatedUtc) : "none";

            _warnings = new List<string>(app.Env.Warnings);
            for (int i = 0; i < app.Repo.Warnings.Count; i++)
                _warnings.Add(app.Repo.Warnings[i]);

            if (!string.IsNullOrEmpty(app.Env.DefaultAgent))
            {
                bool foundDefault = false;
                for (int i = 0; i < records.Count; i++)
                {
                    if (string.Equals(records[i].Id, app.Env.DefaultAgent, StringComparison.OrdinalIgnoreCase))
                    {
                        foundDefault = true;
                        break;
                    }
                }
                if (!foundDefault)
                    _warnings.Add("default_agent '" + app.Env.DefaultAgent + "' has no matching agent definition.");
            }
        }

        public override void Draw(App app, Frame frame, Rect area, bool focused)
        {
            int y = area.Y;
            frame.Put(area.X, y++, "XAGENT", Tone.Bright);
            frame.Put(area.X, y++, "OpenCode agent manager and installer", Tone.Dim);
            if (_managed == 0)
                frame.Put(area.X, y++, "First time here? Press i to install an agent, or F1 for help.", Tone.Dim);
            y++;

            Section(frame, area, ref y, "ENVIRONMENT");
            int label = Math.Min(16, Math.Max(10, area.W / 4));
            LabelValue(frame, area.X, y++, label, area.W, "config root", app.Env.PrimaryConfigDir, Tone.Default);
            LabelValue(frame, area.X, y++, label, area.W, "agent dir", app.Env.PrimaryAgentDir, Tone.Default);
            LabelValue(frame, area.X, y++, label, area.W, "config files", app.Env.ConfigFiles.Count.ToString(), Tone.Default);
            LabelValue(frame, area.X, y++, label, area.W, "default agent",
                string.IsNullOrEmpty(app.Env.DefaultAgent) ? "(not set)" : app.Env.DefaultAgent, Tone.Bright);
            y++;

            Section(frame, area, ref y, "OVERVIEW");
            int col = area.W / 2;
            int left = area.X;
            int right = area.X + col;
            _overviewTop = y;
            _overviewSplit = right;

            frame.Put(left, y, "AGENTS", Tone.Dim);
            frame.Put(right, y++, "BACKUPS", Tone.Dim);
            frame.Put(left, y, TextUtil.Plural(_agents, "agent", "agents"), Tone.Bright);
            frame.Put(right, y++, _backups + " stored", Tone.Bright);
            frame.Put(left, y, _enabled + " enabled", Tone.Default);
            frame.Put(right, y++, "latest " + _latestBackup, Tone.Default);
            frame.Put(left, y, _disabled + " disabled", Tone.Default);
            frame.Put(right, y++, app.Settings.BackupRetentionDays > 0
                ? "retention " + app.Settings.BackupRetentionDays + " days"
                : "retention off", Tone.Default);
            frame.Put(left, y, _managed + " managed", Tone.Default);
            y += 2;
            _overviewBottom = y - 1;

            Section(frame, area, ref y, "WARNINGS");
            if (_warnings.Count == 0)
            {
                frame.Put(area.X, y++, "No warnings.", Tone.Success);
            }
            else
            {
                for (int i = 0; i < _warnings.Count && y < area.Bottom; i++)
                {
                    List<string> lines = TextUtil.Wrap(_warnings[i], Math.Max(10, area.W - 2));
                    for (int j = 0; j < lines.Count && y < area.Bottom; j++)
                    {
                        frame.Put(area.X, y++, (j == 0 ? "! " : "  ") + lines[j], Tone.Warning);
                    }
                }
            }
        }

        public override bool HandleKey(App app, ConsoleKeyInfo key)
        {
            if (key.KeyChar == 'r')
            {
                app.ReloadEnvironment();
                app.RefreshAgents();
                Refresh(app);
                app.Toast("Environment refreshed.");
                return true;
            }
            if (key.KeyChar == 'g')
            {
                app.NavigateTo("Agents");
                return true;
            }
            if (key.KeyChar == 'i')
            {
                app.NavigateTo("Install Agent");
                return true;
            }
            return false;
        }

        public override bool HandleMouse(App app, MouseEvent mouse, Rect area)
        {
            if (mouse.Action == MouseAction.LeftClick
                && mouse.Y >= _overviewTop && mouse.Y <= _overviewBottom)
            {
                app.NavigateTo(mouse.X < _overviewSplit ? "Agents" : "Backups");
                return true;
            }
            return false;
        }

        public override string Hints
        {
            get { return "r refresh   g agents   i install"; }
        }
    }
}
