using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Phase 4, DIVIDE: "÷ 3", three smaller copies fly apart and drift back together, linked by the 9s' zappy beams. The
    /// copies are open (that's how you kill it); if any are left when they meet, their HP adds back up in the air, a ring goes
    /// out, two digits are thrown, and it splits again. Delete the last copy and Σ is deleted.
    /// </summary>
    public sealed partial class SigmaBoss
    {
        private readonly List<SigmaCopy> _copies = new List<SigmaCopy>();
        private bool _divided;
        private Vector2 _driftCenter;
        private float _driftT, _driftTurn;
        private LineRenderer[] _links;
        private bool _merged;
        private string _mergeText = "";

        /// <summary>Σ is in pieces: its copies hold its HP.</summary>
        public bool Divided => _divided;
        public IReadOnlyList<SigmaCopy> Copies
        {
            get
            {
                _copies.RemoveAll(c => c == null || !c.IsAlive);
                return _copies;
            }
        }
        /// <summary>What its copies have left between them.</summary>
        public int CopiesHp
        {
            get
            {
                int sum = 0;
                foreach (SigmaCopy c in Copies) sum += c.Hp;
                return sum;
            }
        }
        public int Splits { get; private set; }
        public int Merges { get; private set; }
        public int CopiesDeleted { get; private set; }
        public int LinkHits { get; private set; }
        public string LastMergeText => _mergeText;
        /// <summary>Every live link beam between two copies (tests, the bot).</summary>
        public IEnumerable<(Vector2 a, Vector2 b)> LinkBeams
        {
            get
            {
                IReadOnlyList<SigmaCopy> c = Copies;
                for (int i = 0; i < c.Count; i++)
                    for (int j = i + 1; j < c.Count; j++)
                        yield return (c[i].transform.position, c[j].transform.position);
            }
        }

        private void StartSplit()
        {
            Splits++;
            _divided = false;
            Vector2 c = transform.position;
            FeelService.Pop(OverHead(3.2f), "÷ " + SigmaRules.Copies, Palette.SigmaSplit, 1.8f);
            AudioService.Play(SfxId.BossCharge, 0.9f, 0f);
        }

        /// <summary>It shudders, then comes apart; true when the copies are out.</summary>
        private bool UpdateSplit()
        {
            float k = Mathf.Clamp01(_moveT / SigmaRules.SplitSeconds);
            if (Visual != null)
            {
                Visual.localPosition = (Vector3)(Random.insideUnitCircle * 0.06f * k);
                Visual.localScale = Vector3.one * (1f + 0.15f * k);
            }
            if (_moveT < SigmaRules.SplitSeconds) return false;
            if (Visual != null)
            {
                Visual.localPosition = Vector3.zero;
                Visual.localScale = Vector3.one;
            }
            Divide();
            return true;
        }

        private void Divide()
        {
            if (Enemy.Spawner == null) return;
            Vector2 c = transform.position;
            _driftCenter = SigmaRules.DriftCenter(Enemy.Spawner.Bounds, PlayerAlive ? (Vector2)Player.transform.position : c);
            _driftTurn = Random.value * 360f;
            int[] hp = SigmaRules.SplitHp(BodyHp, SigmaRules.Copies);
            for (int i = 0; i < hp.Length; i++)
            {
                SigmaCopy copy = Enemy.Spawner.SpawnSigmaCopy(this, c, hp[i], i);
                if (copy != null) _copies.Add(copy);
            }
            _divided = _copies.Count > 0;
            SetBodyHidden(true);
            FeelService.Burst(c, Palette.SigmaSplit, 36, 12f);
            FeelService.Ring(c, 6f, Palette.SigmaSplit, 0.35f, 0.2f);
            FeelService.Shake(0.9f);
            AudioService.Play(SfxId.Shatter, 0.8f, 0.05f);
        }

        private void StartDrift()
        {
            _driftT = 0f;
        }

        private void UpdateDrift(float pdt)
        {
            _driftT += pdt;
            _driftTurn += SigmaRules.DriftSpinDegrees * pdt;
            IReadOnlyList<SigmaCopy> copies = Copies;
            if (copies.Count == 0)
            {
                Finish();
                return;
            }
            float r = SigmaRules.DriftRadius(_driftT);
            Rect b = Enemy.Spawner.Bounds;
            bool together = true;
            for (int i = 0; i < copies.Count; i++)
            {
                SigmaCopy c = copies[i];
                Vector2 spot = SigmaRules.CopySpot(b, _driftCenter, c.Index, SigmaRules.Copies, _driftTurn, r);
                c.Goal = spot;
                if (Vector2.Distance(c.transform.position, _driftCenter) > SigmaRules.MergeRadius + 0.6f) together = false;
            }
            transform.position = _driftCenter; // the hidden body waits where they'll meet
            Enemy.Body.position = _driftCenter;
            UpdateLinks(copies);
            if (together && _driftT > 2f || _driftT >= SigmaRules.DriftSeconds + 2.5f) StartMove(SigmaAct.Merge);
        }

        /// <summary>The 9s' beams between every pair of copies: they zap, they hurt (LINK BEAM), and they sweep as the copies drift.</summary>
        private void UpdateLinks(IReadOnlyList<SigmaCopy> copies)
        {
            if (_links == null)
            {
                _links = new LineRenderer[3];
                for (int i = 0; i < _links.Length; i++) _links[i] = Line($"Link{i}", 0.12f, 7, 4, _arena);
            }
            int n = 0;
            for (int i = 0; i < copies.Count; i++)
                for (int j = i + 1; j < copies.Count && n < _links.Length; j++)
                {
                    Vector2 a = copies[i].transform.position, z = copies[j].transform.position;
                    LineRenderer lr = _links[n++];
                    lr.enabled = true;
                    Vector2 ab = z - a;
                    Vector2 nrm = new Vector2(-ab.y, ab.x).normalized;
                    for (int k = 0; k < 7; k++)
                    {
                        float t = k / 6f;
                        float jit = k == 0 || k == 6 ? 0f : Random.Range(-0.2f, 0.2f);
                        lr.SetPosition(k, a + ab * t + nrm * jit);
                    }
                    lr.widthMultiplier = 0.12f + 0.07f * Mathf.PingPong(Time.time * 20f, 1f);
                    lr.startColor = lr.endColor = Palette.Beam;
                    if (!PlayerAlive) continue;
                    Vector2 p = Player.transform.position;
                    if (Geometry2D.DistanceToSegment(p, a, z) > SigmaRules.LinkHalfWidth + Player.BodyRadius) continue;
                    Vector2 push = Vector2.Dot(nrm, p - a) < 0f ? -nrm : nrm;
                    if (HitWith(SigmaRules.LinkDamage, push, DamageKind.Beam, DamageSource.Of(SigmaMove.Link)))
                    {
                        LinkHits++;
                        Player.Knockback(push * 7f);
                        AudioService.Play(SfxId.Zap, 0.5f, 0.1f);
                    }
                }
            for (; n < _links.Length; n++) _links[n].enabled = false;
        }

        private void HideLinks()
        {
            if (_links == null) return;
            foreach (LineRenderer l in _links)
                if (l != null) l.enabled = false;
        }

        private void StartMerge()
        {
            _merged = false;
            foreach (SigmaCopy c in Copies) c.Goal = _driftCenter;
        }

        /// <summary>They rush together; when they meet, their HP adds up and Σ is whole for a moment. True when it's ready to split again.</summary>
        private bool UpdateMerge()
        {
            IReadOnlyList<SigmaCopy> copies = Copies;
            if (!_merged)
            {
                if (copies.Count == 0)
                {
                    Finish();
                    return false;
                }
                UpdateLinks(copies);
                bool met = true;
                foreach (SigmaCopy c in copies)
                {
                    c.Goal = _driftCenter;
                    c.Rush = true;
                    if (Vector2.Distance(c.transform.position, _driftCenter) > 0.9f) met = false;
                }
                if (!met && _moveT < 1.2f) return false;
                Merge(copies);
                _moveT = 0f;
                return false;
            }
            return _moveT >= SigmaRules.MergeSeconds;
        }

        private void Merge(IReadOnlyList<SigmaCopy> copies)
        {
            _merged = true;
            Merges++;
            var hps = new List<int>();
            foreach (SigmaCopy c in copies) hps.Add(c.Hp);
            int sum = 0;
            foreach (int h in hps) sum += h;
            _mergeText = SigmaRules.MergeText(hps);
            Undivide(_driftCenter, silent: false);
            // Its HP is what the copies had left between them.
            Health h0 = Enemy.Damageable.Health;
            if (sum < h0.Current) h0.TakeDamage(h0.Current - sum);
            Enemy.RefreshLook();
            Vector2 c0 = transform.position;
            FeelService.Pop(OverHead(3.2f), _mergeText, Palette.SigmaSplit, 1.4f);
            FireRing(SigmaRules.MergeRing, 0, 0, c0, SigmaRules.RingShotSpeed * 1.1f);
            FeelService.Shake(1f);
            FeelService.Ring(c0, 7f, Palette.SigmaSplit, 0.4f, 0.15f);
            AudioService.Play(SfxId.BossRoar, 0.7f, 0.05f);
            if (Enemy.Spawner != null && PlayerAlive)
            {
                int[] digits = SigmaRules.ThrowDigits(_rng, 0, SigmaRules.MergeThrows);
                for (int i = 0; i < digits.Length; i++)
                    Throw(digits[i], c0, SigmaRules.ThrowSpot(Enemy.Spawner.Bounds, c0, Player.transform.position, i, digits.Length, 6.5f), 0.6f);
            }
        }

        /// <summary>The copies go (merged or debug) and the body is back at <paramref name="at"/>.</summary>
        private void Undivide(Vector2 at, bool silent)
        {
            foreach (SigmaCopy c in new List<SigmaCopy>(_copies))
                if (c != null) c.Remove(silent);
            _copies.Clear();
            _divided = false;
            HideLinks();
            Enemy.Body.position = at;
            transform.position = at;
            SetBodyHidden(false);
        }

        /// <summary>A copy was deleted: its links break; the last one takes Σ with it.</summary>
        internal void OnCopyDeleted(SigmaCopy copy)
        {
            _copies.Remove(copy);
            CopiesDeleted++;
            if (Copies.Count == 0 && _divided) Finish(copy.transform.position);
        }

        /// <summary>The last copy is gone: Σ is deleted where it fell.</summary>
        private void Finish(Vector2? at = null)
        {
            if (State == SigmaState.Dead || Enemy == null || Enemy.Damageable.IsDead) return;
            Vector2 where = at ?? _driftCenter;
            _divided = false;
            HideLinks();
            Enemy.Body.position = where;
            transform.position = where;
            SetBodyHidden(false);
            // What's left of its own HP goes quietly (its copies' damage was yours already); the last point is your kill.
            Health h = Enemy.Damageable.Health;
            if (h.Current > 1) h.TakeDamage(h.Current - 1);
            _shellOn = false;
            Enemy.Damageable.EndInvulnerability();
            Enemy.Damageable.ApplyDamage(1, Team.Player, Vector2.up, DamageKind.Other);
        }

        private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        private bool _bodyHidden;

        /// <summary>While divided its body is a hidden anchor: nothing drawn, no collider, nothing to hit.</summary>
        private void SetBodyHidden(bool hidden)
        {
            if (_bodyHidden == hidden) return;
            _bodyHidden = hidden;
            foreach (Collider2D c in GetComponents<Collider2D>()) c.enabled = !hidden;
            // Its affix and status looks would keep switching their sprites back on: they wait too.
            if (Enemy.AffixState != null) Enemy.AffixState.enabled = !hidden;
            if (Enemy.Status != null) Enemy.Status.enabled = !hidden;
            if (hidden)
            {
                _hiddenRenderers.Clear();
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                    if (r.enabled)
                    {
                        r.enabled = false;
                        _hiddenRenderers.Add(r);
                    }
            }
            else
            {
                foreach (Renderer r in _hiddenRenderers)
                    if (r != null) r.enabled = true;
                _hiddenRenderers.Clear();
                if (Enemy.Glyph != null) Enemy.Glyph.enabled = true;
            }
        }

        /// <summary>The copies' + shots (they fire at you now and then).</summary>
        internal void CopyShot(Vector2 from)
        {
            if (!PlayerAlive) return;
            Vector2 to = (Vector2)Player.transform.position - from;
            float a = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
            FireShot(a, SigmaRules.StarShotSpeed, 1.1f, false, from + to.normalized * 1.1f);
        }

        internal Color CopyColor => Palette.SigmaSplit;
    }
}
