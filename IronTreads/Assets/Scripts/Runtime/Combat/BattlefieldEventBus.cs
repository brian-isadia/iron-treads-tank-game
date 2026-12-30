using System;
using IronTreads.Core.Ballistics;
using IronTreads.Core.Destructibles;
using UnityEngine;

namespace IronTreads.Runtime.Combat
{
    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly CombatTeam SourceTeam;
        public readonly int SourceInstanceId;

        public NoiseEvent(Vector3 position, float radius, CombatTeam sourceTeam, int sourceInstanceId)
        {
            Position = position;
            Radius = radius;
            SourceTeam = sourceTeam;
            SourceInstanceId = sourceInstanceId;
        }
    }

    public readonly struct ExplosionEvent
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly bool IsMajor;

        public ExplosionEvent(Vector3 position, float radius, bool isMajor)
        {
            Position = position;
            Radius = radius;
            IsMajor = isMajor;
        }
    }

    public readonly struct RicochetEvent
    {
        public readonly Vector3 Position;
        public readonly Vector3 ReflectedDirection;

        public RicochetEvent(Vector3 position, Vector3 reflectedDirection)
        {
            Position = position;
            ReflectedDirection = reflectedDirection;
        }
    }

    public readonly struct CannonFireEvent
    {
        public readonly Vector3 MuzzlePosition;
        public readonly Vector3 Forward;
        public readonly ShellKind ShellKind;
        public readonly CombatTeam Team;
        public readonly int ShooterInstanceId;

        public CannonFireEvent(Vector3 muzzlePosition, Vector3 forward, ShellKind shellKind, CombatTeam team, int shooterInstanceId)
        {
            MuzzlePosition = muzzlePosition;
            Forward = forward;
            ShellKind = shellKind;
            Team = team;
            ShooterInstanceId = shooterInstanceId;
        }
    }

    public readonly struct CoverCrumbleEvent
    {
        public readonly Vector3 Position;
        public readonly CoverMaterialKind MaterialKind;
        public readonly bool Destroyed;

        public CoverCrumbleEvent(Vector3 position, CoverMaterialKind materialKind, bool destroyed)
        {
            Position = position;
            MaterialKind = materialKind;
            Destroyed = destroyed;
        }
    }

    public readonly struct CombatCalloutEvent
    {
        public readonly Vector3 WorldPosition;
        public readonly string Message;
        public readonly Color Color;

        public CombatCalloutEvent(Vector3 worldPosition, string message, Color color)
        {
            WorldPosition = worldPosition;
            Message = message;
            Color = color;
        }
    }

    /// <summary>
    /// Zero-allocation scene event bus decoupling combat actors from AI listeners, VFX, Audio, Camera Shake, and HUD.
    /// </summary>
    public static class BattlefieldEventBus
    {
        public static event Action<NoiseEvent> NoiseEmitted;
        public static event Action<ExplosionEvent> ExplosionOccurred;
        public static event Action<RicochetEvent> RicochetOccurred;
        public static event Action<CannonFireEvent> CannonFired;
        public static event Action<CoverCrumbleEvent> CoverCrumbled;
        public static event Action<CombatCalloutEvent> CombatCallout;
        public static event Action<float> CameraTraumaRequested;

        public static void RaiseNoise(in NoiseEvent evt) => NoiseEmitted?.Invoke(evt);
        public static void RaiseExplosion(in ExplosionEvent evt) => ExplosionOccurred?.Invoke(evt);
        public static void RaiseRicochet(in RicochetEvent evt) => RicochetOccurred?.Invoke(evt);
        public static void RaiseCannonFired(in CannonFireEvent evt) => CannonFired?.Invoke(evt);
        public static void RaiseCoverCrumbled(in CoverCrumbleEvent evt) => CoverCrumbled?.Invoke(evt);
        public static void RaiseCombatCallout(in CombatCalloutEvent evt) => CombatCallout?.Invoke(evt);
        public static void RaiseCameraTrauma(float trauma) => CameraTraumaRequested?.Invoke(trauma);
    }
}
