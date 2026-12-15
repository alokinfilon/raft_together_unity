using System;
using Game.Core.Ports;
using Game.Core.Run;
using Game.Core.Tutorial;
using Game.Gameplay.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>The words and the halo of the tutorial, inside the HUD's safe area. It sits high, clear of
    /// the raft and the course, and only its Skip button takes touches.</summary>
    public sealed class TutorialPromptView : MonoBehaviour
    {
        static readonly Color Halo = new Color(1f, 0.9f, 0.2f, 0.45f);

        Text _text;
        Image _halo;
        Button _skip;
        float _pulse;
        Action<float> _tick;

        public static TutorialPromptView Make(Transform safeRoot, ITextSource texts, Action skipped)
        {
            var node = Ui.Node(safeRoot, "TutorialPrompt");
            Ui.Pin(node, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(900f, 140f));
            var view = node.gameObject.AddComponent<TutorialPromptView>();
            view._text = Ui.Label(node, "Text", 44, Color.white);
            Ui.Stretch(view._text.rectTransform);
            Ui.Outline(view._text, new Color(0f, 0f, 0f, 0.8f), 3f);
            view._skip = Ui.Button(node, "Skip", 30, new Vector2(200f, 70f), skipped);
            view._skip.SetText(texts.Text("tutorial.skip"));
            Ui.Pin((RectTransform)view._skip.transform, new Vector2(1f, 0f), new Vector2(0f, -50f), new Vector2(200f, 70f));
            view._halo = Ui.Fill(safeRoot, "TutorialHalo", Halo);
            view._halo.raycastTarget = false;
            view._halo.gameObject.SetActive(false);
            node.gameObject.SetActive(false);
            return view;
        }

        public Action<float> Tick { set => _tick = value; }

        public void Show(string text, RectTransform highlight)
        {
            gameObject.SetActive(true);
            _text.text = text;
            if (highlight == null)
            {
                _halo.gameObject.SetActive(false);
                return;
            }
            var rect = _halo.rectTransform;
            rect.SetParent(highlight, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-24f, -24f);
            rect.offsetMax = new Vector2(24f, 24f);
            _halo.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (this == null) return;
            gameObject.SetActive(false);
            if (_halo != null) _halo.gameObject.SetActive(false);
        }

        public void Remove()
        {
            if (this == null) return;
            if (_halo != null) Destroy(_halo.gameObject);
            Destroy(gameObject);
        }

        /// <summary>The words and the shape stay; the pulse is only added while the screen is not calm.</summary>
        public bool Calm { get; set; }

        void Update()
        {
            _tick?.Invoke(Time.deltaTime);
            if (_halo == null || !_halo.gameObject.activeSelf) return;
            _pulse += Time.unscaledDeltaTime * 4f;
            var colour = Halo;
            if (!Calm) colour.a = 0.3f + 0.2f * Mathf.Sin(_pulse);
            _halo.color = colour;
        }
    }

    /// <summary>Shows a tutorial for one run: reads the run each frame, builds the facts, moves the
    /// sequence, and tells its owner when it ends. It changes nothing in the run.</summary>
    public sealed class TutorialPresenter
    {
        readonly TutorialSequence _sequence;
        readonly RunScope _run;
        readonly ITextSource _texts;
        readonly TutorialPromptView _view;
        readonly Func<string, RectTransform> _control;
        readonly Action<bool> _completed;
        readonly Action<string> _cue;
        int _shown = -1;
        bool _reported, _won;

        public TutorialSequence Sequence => _sequence;

        public TutorialPresenter(TutorialSequence sequence, RunScope run, ITextSource texts, TutorialPromptView view,
            Func<string, RectTransform> control, Action<bool> completed, Action<string> cue = null)
        {
            _sequence = sequence;
            _run = run;
            _texts = texts;
            _view = view;
            _control = control;
            _completed = completed;
            _cue = cue;
            _sequence.Start();
            _view.Tick = Tick;
            run.Bag.Add(run.Events.PhaseChanged.Subscribe(OnPhase));
            run.Own(Remove);
            Redraw();
        }

        public void Skip()
        {
            _sequence.Skip();
            Finish(true);
        }

        void OnPhase(PhaseChange change)
        {
            if (change.To != RunPhase.Won) return;
            _won = true;
            Tick(0f);
        }

        /// <summary>Called every frame by the prompt; scaled time, so a pause freezes the timers.</summary>
        public void Tick(float delta)
        {
            if (_reported || _run.IsDisposed) return;
            var energy = _run.Energy;
            var facts = new TutorialFacts(_run.Phase, _run.Motor.GrantedThrust, _run.Motor.AppliedSteer,
                energy.Maximum > 0 ? (float)(energy.Value / energy.Maximum) : 0f, _run.Referee.PickupCount, _won);
            _sequence.Tick(facts, delta);
            if (_sequence.IsOver) Finish(_sequence.State == TutorialState.Skipped);
            else Redraw();
        }

        void Redraw()
        {
            if (_sequence.Changes == _shown || !_sequence.IsRunning) return;
            _shown = _sequence.Changes;
            var step = _sequence.Current;
            _view.Show(_texts.Text(step.TextKey), _control(step.Control));
            if (step.CueId.Length > 0) _cue?.Invoke(step.CueId);
        }

        void Finish(bool skipped)
        {
            if (_reported) return;
            _reported = true;
            _view.Hide();
            _completed(skipped);
        }

        void Remove()
        {
            _view.Tick = null;
            _view.Remove();
        }
    }
}
