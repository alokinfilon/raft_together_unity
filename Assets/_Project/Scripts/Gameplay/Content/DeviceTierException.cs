using System;
using Game.Core.App;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>A phone model that was measured to be tiered wrongly by its numbers. It stays inside the
    /// app; nothing is sent anywhere. Each entry cites the performance record that showed it.</summary>
    [Serializable]
    public sealed class DeviceTierException
    {
        [SerializeField] string _modelContains;
        [SerializeField] TierLevel _level;
        [SerializeField] string _reason;
        [SerializeField] string _record;
        [SerializeField] string _date;

        public string ModelContains => _modelContains;
        public TierLevel Level => _level;
        public string Reason => _reason;
        /// <summary>The record file in docs/performance-records that shows the model is wrongly tiered.</summary>
        public string Record => _record;
        public string Date => _date;

        public DeviceException ToException() => new DeviceException(_modelContains, _level);

        public bool IsComplete() =>
            !string.IsNullOrWhiteSpace(_modelContains) && !string.IsNullOrWhiteSpace(_reason)
            && !string.IsNullOrWhiteSpace(_record) && DateTime.TryParse(_date, out _);
    }
}
