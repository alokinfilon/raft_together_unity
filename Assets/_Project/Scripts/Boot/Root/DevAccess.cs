#if UNITY_EDITOR || GAME_DEV
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Core.App;
using Game.Core.Ports;
using Game.Core.Profile;

namespace Game.Boot.Root
{
    /// <summary>What the development tools and the tests may set on one root before it composes
    /// itself. It exists only where those tools do, and belongs to the root, not to the program.
    /// Wrappers are registered while the scene wakes; once the root has composed, registering one
    /// is an error, since it would silently do nothing.</summary>
    public sealed class DevAccess
    {
        readonly Dictionary<Type, Delegate> _wrappers = new Dictionary<Type, Delegate>();

        /// <summary>Where progress and settings are kept. Left empty, the device's own folder.</summary>
        public string DataFolder;
        /// <summary>Trial tuning: changes the rules of every run before it starts (phase 25). Never set in release.</summary>
        public Func<Game.Core.Run.RunRules, Game.Core.Run.RunRules> RulesAdjust;
        /// <summary>Lets the menu start a locked level (never an unknown id). Never set in release.</summary>
        public bool PlayAnyLevel;
        /// <summary>Shows every text longer and accented, to find clipped layouts. Development builds only.</summary>
        public bool PseudoText;
        /// <summary>Called once the root is composed, before it starts.</summary>
        public Action<AppRoot> Composed;
        /// <summary>What the root settled on, set before it applies the wrappers, for a wrapper to read.</summary>
        public string Folder { get; internal set; }
        public IProfileSerializer Serializer { get; internal set; }
        /// <summary>True once the root has taken what was registered.</summary>
        public bool Sealed { get; private set; }

        /// <summary>Puts something in front of a port: given the real one, it returns what to use.
        /// One wrapper to a port; a second replaces the first.</summary>
        public void Wrap<TPort>(Func<TPort, TPort> wrapper) where TPort : class
        {
            if (Sealed) throw new InvalidOperationException("The root is composed; " + typeof(TPort).Name + " can no longer be wrapped");
            _wrappers[typeof(TPort)] = wrapper;
        }

        /// <summary>What the root uses for a port: the real one, or what the wrapper made of it.</summary>
        public TPort Apply<TPort>(TPort real) where TPort : class =>
            _wrappers.TryGetValue(typeof(TPort), out var wrapper) ? ((Func<TPort, TPort>)wrapper)(real) : real;

        /// <summary>Runs before a named boot stage; a task that does not end makes that stage run out
        /// of time, to see what the start does then.</summary>
        public Func<string, CancellationToken, Task> BeforeStage;

        /// <summary>The stages, each held by <see cref="BeforeStage"/> when it is set.</summary>
        internal IReadOnlyList<IBootStage> Hold(IReadOnlyList<IBootStage> stages)
        {
            if (BeforeStage == null) return stages;
            var held = new List<IBootStage>();
            foreach (var stage in stages) held.Add(new HeldStage(stage, BeforeStage));
            return held;
        }

        sealed class HeldStage : IBootStage
        {
            readonly IBootStage _inner;
            readonly Func<string, CancellationToken, Task> _before;
            public HeldStage(IBootStage inner, Func<string, CancellationToken, Task> before) { _inner = inner; _before = before; }
            public string Name => _inner.Name;
            public bool Required => _inner.Required;
            public float DeadlineSeconds => _inner.DeadlineSeconds;
            public async Task RunAsync(CancellationToken token)
            {
                await _before(_inner.Name, token);
                await _inner.RunAsync(token);
            }
            public void Fallback() => _inner.Fallback();
        }

        /// <summary>The root calls this once it has composed.</summary>
        public void Seal() => Sealed = true;
    }
}
#endif
