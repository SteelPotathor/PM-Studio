using UnityEngine;

namespace PMStudio.Jeu
{
    /// <summary>
    /// La patience du client pendant un appel, de 1 (pleine) à 0 (il raccroche).
    /// Elle baisse avec le temps, plus vite pour un client impatient, et bouge selon les répliques du conseiller.
    /// </summary>
    class PatienceGauge
    {
        readonly float _drainPerSecond;

        public float Value { get; private set; } = 1f;
        public bool IsEmpty => Value <= 0f;

        /// <param name="patience">La patience du profil, de 1 (s'énerve vite) à 5 (très patient).</param>
        /// <param name="baseSeconds">Le temps pour vider la jauge, sans compter la patience.</param>
        /// <param name="secondsPerPatiencePoint">Le temps ajouté par point de patience.</param>
        public PatienceGauge(int patience, float baseSeconds, float secondsPerPatiencePoint)
        {
            float secondsToEmpty = baseSeconds + secondsPerPatiencePoint * Mathf.Clamp(patience, 1, 5);
            _drainPerSecond = 1f / Mathf.Max(1f, secondsToEmpty);
        }

        public void Tick(float deltaSeconds) => Value = Mathf.Max(0f, Value - deltaSeconds * _drainPerSecond);

        /// <summary>Ajoute la note d'une réplique (de -2 à +2), chaque point valant stepPerPoint.</summary>
        public void ApplyNote(int note, float stepPerPoint) => Value = Mathf.Clamp01(Value + note * stepPerPoint);
    }
}
