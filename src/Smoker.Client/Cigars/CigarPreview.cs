using System;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.CameraControl;
using UnityEngine;

namespace Smoker.Client
{
    internal enum CigarShown { Off, Cigar, Box, InTheMouth }

    internal enum CigarBoxChoice { Gavan, Dozor, Port }

    internal enum CigarSmoked { Off, Gavan, Dozor, Port }

    internal enum CigarHeldBy { View, LeftHand, RightHand }

    /// <summary>F12 "Cigars (testing)": the cigars and boxes drawn in front of you, in a hand or in the mouth, to judge their size, look and
    /// places before any animation is made. Looks only: no item, no smoke, nothing in the inventory. Off, it does nothing at all;
    /// it never turns itself on (Bind puts it back to Off at every start).</summary>
    internal sealed class CigarPreview : MonoBehaviour
    {
        public CigarPreview(System.IntPtr pointer) : base(pointer) { }

        private const string Section = "Cigars (testing)";

        private static ConfigEntry<CigarSmoked> _smoke;
        private static ConfigEntry<CigarShown> _show;
        private static ConfigEntry<CigarBoxChoice> _design;
        private static ConfigEntry<CigarHeldBy> _heldBy;
        private static ConfigEntry<bool> _open, _takeOut, _cut, _cigarette, _log;
        private static ConfigEntry<float> _angle, _takeTo, _spread, _raise, _x, _y, _z, _pitch, _yaw, _roll;
        private static ConfigEntry<int> _left;

        private Transform _root, _cigar, _taken, _beside;
        private CigarBoxModel _box;
        private CigarShown _built;
        private CigarBoxDesign _builtOf;
        private Quaternion _inPalm = UMath.QuaternionIdentity;
        private Transform _palm;
        private float _lid, _out, _dressed;
        private int _slot = -1, _count = -1;
        private bool _failed, _asked, _hooked;

        public static void Bind(ConfigFile config)
        {
            // Listed while the models are being judged, in this order. BEFORE A RELEASE: SmokerPlugin.Hidden(text, range) again.
            // (hidden entries lose their section's heading in BetterBepInEx: Joel couldn't find them, 2026-12-25)
            var order = 100;
            ConfigEntry<T> B<T>(string name, T value, string text, AcceptableValueBase range = null) =>
                config.Bind(Section, name, value, new ConfigDescription(text, range, new ConfigurationManagerAttributes { Order = order-- }));
            AcceptableValueRange<float> R(float a, float b) => new AcceptableValueRange<float>(a, b);

            _smoke = B("Smoke a cigar", CigarSmoked.Off, "Testing: the next cigarette you smoke is a cigar instead, taken from this box and lit, smoked and dropped as one. " +
                                                       "Gavan: a robusto from the wooden box. Dozor: a panetela from the travel case. Port: a robusto from the wide wooden box. Off again at every start.");
            _smoke.Value = CigarSmoked.Off;
            _show = B("Show", CigarShown.Off, "Testing: draws a cigar or a cigar box in front of you, in a raid or the hideout. Off again at every start.");
            _show.Value = CigarShown.Off;
            _design = B("Which", CigarBoxChoice.Gavan, "The box shown, and whose cigar: Gavan (wooden box, 10 robustos), Dozor (travel case, 5 panetelas) or Port (wide wooden box, 20 robustos).");
            _heldBy = B("Held by", CigarHeldBy.View, "View: fixed in front of the camera. LeftHand / RightHand: follows that palm, starting the way it faces in the view.");
            _open = B("Lid open", false, "Opens and shuts the box's lid.");
            _angle = B("Lid angle when open", 105f, "Degrees.", R(0f, CigarBoxDesign.LidLimit));
            _left = B("Cigars left", 20, "How many are in the box (as many as fit).", new AcceptableValueRange<int>(0, 20));
            _takeOut = B("Take one out", false, "On: the lid opens and the next cigar is lifted out. Off: it goes back.");
            _takeTo = B("Take it this far", 1f, "Where the cigar stops on its way out: 0 in its slot, 1 held clear of the box.", R(0f, 1f));
            _cut = B("Head cut", false, "The cigar with its head clipped, ready to light.");
            _cigarette = B("Cigarette for scale", false, "Lays an ordinary Smoker cigarette beside it.");
            _spread = B("Cigar spacing (mm)", 0f, "Moves the cigars in the box apart, on top of the design's own spacing.", R(-1f, 3f));
            _raise = B("Cigar height (mm)", 0f, "Raises each layer by this much.", R(-2f, 5f));
            _x = B("Move X (cm)", 0f, "Right, from where it is by default.", R(-30f, 30f));
            _y = B("Move Y (cm)", 0f, "Up.", R(-30f, 30f));
            _z = B("Move Z (cm)", 0f, "Away.", R(-30f, 30f));
            _pitch = B("Turn X (deg)", 0f, "Tips it.", R(-180f, 180f));
            _yaw = B("Turn Y (deg)", 0f, "Turns it.", R(-180f, 180f));
            _roll = B("Turn Z (deg)", 0f, "Rolls it.", R(-180f, 180f));
            _log = B("Write its place to the log", false, "Tick once it sits right: writes where it is (from the camera, or in the palm) to LogOutput.log. Unticks itself.");
            _log.Value = false;
        }

        /// <summary>Which box a smoke comes from instead of its pack; null: its own.</summary>
        public static CigarBoxDesign Smokes => _smoke == null ? null : _smoke.Value switch
        {
            CigarSmoked.Gavan => CigarBoxDesign.Gavan,
            CigarSmoked.Dozor => CigarBoxDesign.Dozor,
            CigarSmoked.Port => CigarBoxDesign.Port,
            _ => null,
        };

        private static CigarBoxDesign Design => _design.Value == CigarBoxChoice.Dozor ? CigarBoxDesign.Dozor
            : _design.Value == CigarBoxChoice.Port ? CigarBoxDesign.Port : CigarBoxDesign.Gavan;

        private void Update()
        {
            if (_show == null || (_show.Value == CigarShown.Off && _root == null))
            {
                return;
            }

            if (_show.Value == CigarShown.Off || View() == null)
            {
                Clear();
                _failed = false;
                return;
            }

            if (_failed)
            {
                return;
            }

            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                _failed = true;         // (until it is switched off and on: not an error a frame)
                SmokerPlugin.Logger.LogError($"Smoker: the cigar preview stopped: {ex}");
                Clear();
            }
        }

        private static Camera View() => CameraManager.Instance?.Camera;

        private void Tick()
        {
            if (_root == null || _built != _show.Value || _builtOf != Design)
            {
                Clear();
                if (!Build())
                {
                    return;
                }
            }

            // the game's shader may come in after us (or change with the raid)
            if (Time.unscaledTime > _dressed + 1f)
            {
                Dress();
            }

            if (_cigar != null)
            {
                CigarModel.Shape(_cigar, _builtOf.Cigar, _cut.Value, false);
            }

            if (_box != null)
            {
                TickBox(Time.deltaTime);
            }

            Beside();
        }

        private bool Build()
        {
            if (!PropKit.Ready && !ClipLibrary.Load())
            {
                throw new InvalidOperationException("Smoker's bundle isn't loaded");
            }

            if (!GameFinish.HasDonor && !_asked)
            {
                _asked = true;
                GameModels.PreloadTools();          // (a raid has asked already; the hideout hasn't)
            }

            _built = _show.Value;
            _builtOf = Design;
            _root = new GameObject("SmokerCigarPreview").transform;
            _root.gameObject.layer = LayerMask.NameToLayer("Player");
            if (_built == CigarShown.Box)
            {
                _box = new CigarBoxModel(_root, _builtOf, _left.Value);
                _taken = CigarModel.Build(_root, "Taken", _builtOf.Cigar, false, false);
                _taken.gameObject.SetActive(false);
                (_lid, _out, _slot, _count) = (0f, 0f, -1, _left.Value);
                _box.Lay(_count, Lying);
            }
            else
            {
                _cigar = CigarModel.Build(_root, "Cigar", _builtOf.Cigar, _cut.Value, false);
            }

            _dressed = Time.unscaledTime;
            _palm = null;
            Application.onBeforeRender += Place;
            _hooked = true;
            var d = _builtOf;
            SmokerPlugin.Logger.LogInfo($"Smoker: cigar preview: {_built}, {d.Name} ({d.Width * 1000f:0} x {d.Length * 1000f:0} x {d.Height * 1000f:0} mm; cigar " +
                                     $"{d.Cigar.Length * 1000f:0} x {d.Cigar.Radius * 2000f:0.0} mm), game shader {GameFinish.HasDonor}");
            return true;
        }

        private void Dress()
        {
            _dressed = Time.unscaledTime;
            _box?.Dress();
            foreach (var c in new[] { _cigar, _taken })
            {
                if (c != null)
                {
                    CigarModel.Dress(c, _builtOf.Cigar);
                }
            }
        }

        private const int Lying = 5;            // how its cigars have come to lie (CigarRest)

        private void TickBox(float dt)
        {
            var state = _box.State;
            if (_count != _left.Value && _slot < 0)
            {
                _count = _left.Value;
                _box.Lay(_count, Lying);
            }

            // the lid stays up while a cigar is out
            _lid = UMath.MoveTowards(_lid, _open.Value || _takeOut.Value || _slot >= 0 ? 1f : 0f, dt / 0.8f);
            state.SetLid(UMath.SmoothStep(0f, _slot >= 0 || _takeOut.Value ? UMath.Max(_angle.Value, _builtOf.LidClear) : _angle.Value, _lid));
            if (_takeOut.Value && _slot < 0 && _lid >= 1f)
            {
                var next = _builtOf.TakenAt(state.Count);
                if (state.Take(next))
                {
                    (_slot, _out) = (next, 0f);
                }
            }

            if (_slot >= 0)
            {
                _out = UMath.MoveTowards(_out, _takeOut.Value ? _takeTo.Value : 0f, dt / 1.4f);
                if (!_takeOut.Value && _out <= 0f && state.PutBack(_slot))
                {
                    _slot = -1;
                }
            }

            // (out as the clips draw it: 0.8 s)
            _box.Since(_slot >= 0 ? _out * CigarGive.Still : float.MinValue);
            _box.Show(_spread.Value * 0.001f, _raise.Value * 0.001f);
            var taken = _slot >= 0;
            if (_taken.gameObject.activeSelf != taken)
            {
                _taken.gameObject.SetActive(taken);
            }

            if (taken)
            {
                var (at, tip) = _builtOf.Extract(_slot, _out);
                CigarModel.Shape(_taken, _builtOf.Cigar, _cut.Value && _out >= 1f, false);
                _taken.SetLocalPositionAndRotation(CigarBoxModel.V(at),
                    Quaternion.AngleAxis(tip, UMath.Vector3Right) * Quaternion.AngleAxis(CigarBoxDesign.Roll(_slot) * (1f - _out), UMath.Vector3Forward));
            }
        }

        private void Beside()
        {
            if (_cigarette.Value && _beside == null)
            {
                _beside = Instantiate(PropKit.Cigarette, _root, false).transform;
                Hierarchy.SetLayer(_beside, _root.gameObject.layer);
                GameFinish.Apply(_beside, 0);
                _beside.gameObject.SetActive(true);
                var p = SmokableProfile.Cigarette;
                var at = _box != null
                    ? new Vector3 { x = -_builtOf.Width * 0.5f - 0.015f, y = p.Radius, z = -p.Length * 0.5f }
                    : new Vector3 { x = -_builtOf.Cigar.Radius - 0.012f, y = 0f, z = 0f };
                _beside.SetLocalPositionAndRotation(at, UMath.QuaternionIdentity);
            }
            else if (!_cigarette.Value && _beside != null)
            {
                Destroy(_beside.gameObject);
                _beside = null;
            }
        }

        // --- where it is drawn ---------------------------------------------------------------------------------------------
        /// <summary>Just before each frame is drawn: the view and the hands are in their final places by then.</summary>
        private void Place()
        {
            var cam = View();
            if (_root == null || cam == null)
            {
                return;
            }

            var eye = cam.transform;
            var (at, turn) = Default();
            var move = UMath.Mul(new Vector3 { x = _x.Value, y = _y.Value, z = _z.Value }, 0.01f);
            turn = turn * Quaternion.Euler(_pitch.Value, _yaw.Value, _roll.Value);
            var palm = _built == CigarShown.InTheMouth ? null : Palm();
            if (palm == null)
            {
                _palm = null;
                _root.SetPositionAndRotation(UMath.Add(eye.position, eye.rotation * (UMath.Add(at, move))), eye.rotation * turn);
            }
            else
            {
                // (the palm as drawn: the game squashes the hands along the view, TrueLength)
                var hand = TrueLength.Live(palm);
                if (_palm != palm)
                {
                    _palm = palm;
                    _inPalm = Quaternion.Inverse(hand) * eye.rotation;
                }

                var axes = hand * _inPalm;
                _root.SetPositionAndRotation(UMath.Sub(UMath.Add(palm.position, axes * move), axes * turn * HeldAt()), axes * turn);
            }

            if (_log.Value)
            {
                _log.Value = false;
                var from = palm != null ? palm : eye;
                var back = Quaternion.Inverse(palm != null ? TrueLength.Live(palm) : eye.rotation);
                var p = back * (UMath.Sub(_root.position, from.position));
                var q = back * _root.rotation;
                SmokerPlugin.Logger.LogInfo($"Smoker: cigar preview placed: {_built} {_builtOf.Id} from {(palm != null ? palm.name : "the camera")}: position ({p.x:0.0000}, {p.y:0.0000}, {p.z:0.0000}) m, " +
                                         $"rotation ({q.x:0.00000}, {q.y:0.00000}, {q.z:0.00000}, {q.w:0.00000}); spacing {_spread.Value:0.00} mm, height {_raise.Value:0.00} mm, lid {_angle.Value:0} deg");
            }
        }

        /// <summary>From the camera, in its axes.</summary>
        private (Vector3 At, Quaternion Turn) Default()
        {
            switch (_built)
            {
                case CigarShown.Box:
                    // held low, tipped toward the eyes
                    return (new Vector3 { x = 0f, y = -0.11f, z = 0.40f }, Quaternion.Euler(-38f, 0f, 0f));
                case CigarShown.InTheMouth:
                    // where the lips hold a cigarette, a cigar's own depth in them
                    var turn = Quaternion.LookRotation(ArmedSmoke.CornerDir, UMath.Vector3Up);
                    return (UMath.Sub(ArmedSmoke.Mouth, turn * new Vector3 { x = 0f, y = 0f, z = _builtOf.Cigar.LipDepth }), turn);
                default:
                    return (new Vector3 { x = -0.05f, y = -0.03f, z = 0.27f }, Quaternion.Euler(-14f, 72f, 0f));
            }
        }

        /// <summary>The point of it the palm holds, in its own frame.</summary>
        private Vector3 HeldAt()
        {
            if (_box == null)
            {
                return new Vector3 { x = 0f, y = 0f, z = _builtOf.Cigar.GripZ };
            }

            foreach (var (name, at, _) in _builtOf.Points())
            {
                if (name == (_heldBy.Value == CigarHeldBy.LeftHand ? "LeftGrip" : "RightRest"))
                {
                    return CigarBoxModel.V(at);
                }
            }

            return UMath.Vector3Zero;
        }

        private static Transform Palm()
        {
            if (_heldBy.Value == CigarHeldBy.View || !Singleton<GameWorld>.Instantiated)
            {
                return null;
            }

            var player = Singleton<GameWorld>.Instance.MainPlayer;
            var bones = player != null ? player.PlayerBones : null;
            return bones == null ? null : _heldBy.Value == CigarHeldBy.LeftHand ? bones.LeftPalm : bones.RightPalm;
        }

        private void Clear()
        {
            if (_hooked)
            {
                Application.onBeforeRender -= Place;
                _hooked = false;
            }

            if (_root != null)
            {
                Destroy(_root.gameObject);
            }

            _root = _cigar = _taken = _beside = _palm = null;
            _box = null;
            _slot = -1;
            _asked = false;
        }

        private void OnDestroy() => Clear();
    }
}
