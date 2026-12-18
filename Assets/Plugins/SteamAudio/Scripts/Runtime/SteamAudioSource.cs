//
// Copyright 2017-2023 Valve Corporation.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
//

using AOT;
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SteamAudio
{
    public enum DistanceAttenuationInput
    {
        CurveDriven,
        PhysicsBased
    }

    public enum AirAbsorptionInput
    {
        SimulationDefined,
        UserDefined
    }

    public enum DirectivityInput
    {
        SimulationDefined,
        UserDefined
    }

    public enum OcclusionInput
    {
        SimulationDefined,
        UserDefined
    }

    public enum TransmissionInput
    {
        SimulationDefined,
        UserDefined
    }

    public enum ReflectionsType
    {
        Realtime,
        BakedStaticSource,
        BakedStaticListener
    }

    public struct AudioSourceAttenuationData
    {
        public AudioRolloffMode rolloffMode;
        public float minDistance;
        public float maxDistance;
        public AnimationCurve curve;
    }

    [AddComponentMenu("Steam Audio/Steam Audio Source")]
    [DefaultExecutionOrder(200)] // PROJECT PATCH: parameters sent last in the frame, see LateUpdate
    public class SteamAudioSource : MonoBehaviour
    {
        [Header("HRTF Settings")]
        public bool directBinaural = true;
        public HRTFInterpolation interpolation = HRTFInterpolation.Nearest;
        public bool perspectiveCorrection = false;

        [Header("Attenuation Settings")]
        public bool distanceAttenuation = false;
        public DistanceAttenuationInput distanceAttenuationInput = DistanceAttenuationInput.CurveDriven;
        public float distanceAttenuationValue = 1.0f;
        public bool airAbsorption = false;
        public AirAbsorptionInput airAbsorptionInput = AirAbsorptionInput.SimulationDefined;
        [Range(0.0f, 1.0f)]
        public float airAbsorptionLow = 1.0f;
        [Range(0.0f, 1.0f)]
        public float airAbsorptionMid = 1.0f;
        [Range(0.0f, 1.0f)]
        public float airAbsorptionHigh = 1.0f;

        [Header("Directivity Settings")]
        public bool directivity = false;
        public DirectivityInput directivityInput = DirectivityInput.SimulationDefined;
        [Range(0.0f, 1.0f)]
        public float dipoleWeight = 0.0f;
        [Range(0.0f, 4.0f)]
        public float dipolePower = 0.0f;
        [Range(0.0f, 1.0f)]
        public float directivityValue = 1.0f;

        [Header("Occlusion Settings")]
        public bool occlusion = false;
        public OcclusionInput occlusionInput = OcclusionInput.SimulationDefined;
        public OcclusionType occlusionType = OcclusionType.Raycast;
        [Range(0.0f, 4.0f)]
        public float occlusionRadius = 1.0f;
        [Range(1, 128)]
        public int occlusionSamples = 16;
        [Range(0.0f, 1.0f)]
        public float occlusionValue = 1.0f;
        public bool transmission = false;
        public TransmissionType transmissionType = TransmissionType.FrequencyIndependent;
        public TransmissionInput transmissionInput = TransmissionInput.SimulationDefined;
        [Range(0.0f, 1.0f)]
        public float transmissionLow = 1.0f;
        [Range(0.0f, 1.0f)]
        public float transmissionMid = 1.0f;
        [Range(0.0f, 1.0f)]
        public float transmissionHigh = 1.0f;
        [Range(1, 8)]
        public int maxTransmissionSurfaces = 1;

        [Header("Direct Mix Settings")]
        [Range(0.0f, 1.0f)]
        public float directMixLevel = 1.0f;

        [Header("Reflections Settings")]
        public bool reflections = false;
        public ReflectionsType reflectionsType = ReflectionsType.Realtime;
        public bool useDistanceCurveForReflections = false;
        public SteamAudioBakedSource currentBakedSource = null;
        public IntPtr reflectionsIR = IntPtr.Zero;
        public float reverbTimeLow = 0.0f;
        public float reverbTimeMid = 0.0f;
        public float reverbTimeHigh = 0.0f;
        public float hybridReverbEQLow = 1.0f;
        public float hybridReverbEQMid = 1.0f;
        public float hybridReverbEQHigh = 1.0f;
        public int hybridReverbDelay = 0;
        public bool applyHRTFToReflections = false;
        [Range(0.0f, 10.0f)]
        public float reflectionsMixLevel = 1.0f;

        [Header("Pathing Settings")]
        public bool pathing = false;
        public SteamAudioProbeBatch pathingProbeBatch = null;
        // PROJECT PATCH: set by SteamAudioPathingBinder, which gives the scene's batch (or turns pathing off) in its LateUpdate,
        // after SetInputs on a new pooled player or after a scene change (old batch destroyed): no warning for that frame
        [NonSerialized] public bool pathingProbeBatchFromScript = false;
        public bool pathValidation = true;
        public bool findAlternatePaths = true;
        public float[] pathingEQ = new float[3] { 1.0f, 1.0f, 1.0f };
        public float[] pathingSH = new float[16];
        public bool applyHRTFToPathing = false;
        [Range(0.0f, 10.0f)]
        public float pathingMixLevel = 1.0f;
        public bool normalizePathingEQ = false;

#if STEAMAUDIO_ENABLED
        Simulator mSimulator = null;
        Source mSource = null;
        AudioEngineSource mAudioEngineSource = null;
        UnityEngine.Vector3[] mSphereVertices = null;
        UnityEngine.Vector3[] mDeformedSphereVertices = null;
        Mesh mDeformedSphereMesh = null;

        AudioSource mAudioSource = null;
        AudioSourceAttenuationData mAttenuationData = new AudioSourceAttenuationData { };
        DistanceAttenuationModel mCurveAttenuationModel = new DistanceAttenuationModel { };
        GCHandle mThis;
        SteamAudioSettings mSettings = null;

        // PROJECT PATCH: Steam Audio only simulates a source added to the simulator after the next simulator commit, and
        // SteamAudioManager commits only when its simulation thread (pathing) is idle. Until then the source's outputs are
        // the defaults (no occlusion, full transmission: heard through every wall) or those of its previous use (BroAudio
        // reuses pooled AudioPlayers, last played somewhere else). So the source:
        // - stays in the simulator while disabled (in BroAudio's pool): reused, it needs no new commit
        // - is rendered silent (direct and pathing) until simulated where it is now
        int mAddedAtCommit = -1; // SteamAudioManager.SimulatorCommitCount when added to the simulator, -1 = not added
        bool mDirectSimulated = false;
        bool mPathingInputsSent = false;
        bool mPathingSimulated = false;
        bool mPathingSuspended = false, mPathingBeforeDisable = false;

        bool IsInSimulator => mAddedAtCommit >= 0 && SteamAudioManager.SimulatorCommitCount > mAddedAtCommit;
        public bool IsSimulated => mDirectSimulated;
        public float RenderedDirectMixLevel => mDirectSimulated ? directMixLevel : 0.0f;
        public float RenderedPathingMixLevel => mPathingSimulated ? pathingMixLevel : 0.0f;

        private void Awake()
        {
            mSimulator = SteamAudioManager.Simulator;

            var settings = SteamAudioManager.GetSimulationSettings(false);
            mSource = new Source(SteamAudioManager.Simulator, settings);
            mSettings = SteamAudioSettings.Singleton;

            mAudioEngineSource = AudioEngineSource.Create(mSettings.audioEngine);
            if (mAudioEngineSource != null)
            {
                mAudioEngineSource.Initialize(gameObject);
                mAudioEngineSource.UpdateParameters(this);
            }

            mAudioSource = GetComponent<AudioSource>();

            mThis = GCHandle.Alloc(this);

            if ((mSettings.audioEngine == AudioEngineType.Unity &&
                distanceAttenuation &&
                distanceAttenuationInput == DistanceAttenuationInput.CurveDriven) &&
                ((reflections && useDistanceCurveForReflections) || pathing))
            {
                RefreshAttenuationData();

                mCurveAttenuationModel.type = DistanceAttenuationModelType.Callback;
                mCurveAttenuationModel.callback = EvaluateDistanceCurve;
                mCurveAttenuationModel.userData = GCHandle.ToIntPtr(mThis);
                mCurveAttenuationModel.dirty = Bool.False;
            }
        }

        private void Start()
        {
            if (mAudioEngineSource != null)
            {
                mAudioEngineSource.UpdateParameters(this);
            }
        }

        private void OnDestroy()
        {
            // PROJECT PATCH: removed here, not in OnDisable (see mAddedAtCommit)
            SteamAudioManager.RemoveSource(this);
            if (mAddedAtCommit >= 0 && mSource != null && mSimulator != null && mSimulator.Get() != IntPtr.Zero) // not after ShutDown (quit)
            {
                mSource.RemoveFromSimulator(mSimulator);
            }
            mAddedAtCommit = -1;

            if (mAudioEngineSource != null)
            {
                mAudioEngineSource.Destroy();
                mAudioEngineSource = null;
            }

            if (mSource != null)
            {
                mSource.Release();
                mSource = null;
            }
        }

        ~SteamAudioSource()
        {
            if (mThis.IsAllocated)
            {
                mThis.Free();
            }
        }

        private void OnEnable()
        {
            // PROJECT PATCH: added once (see mAddedAtCommit), and silent until simulated where it is now
            if (mAddedAtCommit < 0)
            {
                mSource.AddToSimulator(mSimulator);
                mAddedAtCommit = SteamAudioManager.SimulatorCommitCount;
            }
            mDirectSimulated = false;
            mPathingInputsSent = false;
            mPathingSimulated = false;
            if (mPathingSuspended)
            {
                pathing = mPathingBeforeDisable;
                mPathingSuspended = false;
            }
            SteamAudioManager.AddSource(this);

            if (mAudioEngineSource != null)
            {
                mAudioEngineSource.UpdateParameters(this);
            }
        }

        private void OnDisable()
        {
            // PROJECT PATCH: stays in the simulator and the manager (see mAddedAtCommit), but its pathing stops: the manager
            // passes that to the simulation thread when it is idle. Back on when enabled again
            mPathingBeforeDisable = pathing;
            mPathingSuspended = true;
            pathing = false;
        }

        // PROJECT PATCH: was Update. BroAudio starts its sounds in its LateUpdate, and SteamAudioPathingBinder sets them up
        // after it: sent in Update, a 3D sound played its first frames with the settings of the idle pooled player
        // (2D: no distance attenuation, no occlusion). At a scene start (first frame ~1 s) every enemy was heard at full volume
        private void LateUpdate()
        {
            if (mAudioEngineSource != null)
            {
                mAudioEngineSource.UpdateParameters(this);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (directivity && directivityInput == DirectivityInput.SimulationDefined && dipoleWeight > 0.0f)
            {
                if (mDeformedSphereMesh == null)
                {
                    InitializeDeformedSphereMesh(32, 32);
                }

                DeformSphereMesh();

                var oldColor = Gizmos.color;
                Gizmos.color = Color.red;
                Gizmos.DrawWireMesh(mDeformedSphereMesh, transform.position, transform.rotation);
                Gizmos.color = oldColor;
            }
        }

        // PROJECT PATCH: the attenuation data was only read in Awake, but BroAudio reuses pooled AudioPlayers and
        // sets each sound's rolloff/min/max distance on play: re-read it when a new clip plays
        AudioClip mAttenuationClip = null;

        void RefreshAttenuationData()
        {
            mAttenuationClip = mAudioSource.clip;
            mAttenuationData.rolloffMode = mAudioSource.rolloffMode;
            mAttenuationData.minDistance = mAudioSource.minDistance;
            mAttenuationData.maxDistance = mAudioSource.maxDistance;
            mAttenuationData.curve = mAudioSource.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
        }

        // PROJECT PATCH: softer diffraction around corners than Steam Audio's default model (UTD). With it, sounds heard
        // around a corner were far more muffled than in reality (no simulated reflections here to bring the highs back).
        // Gain per band (low / mid / high) = 1 / (1 + loss * bend angle in radians): 90 degrees = -0.6 / -2.9 / -5.8 dB
        static readonly float[] kDiffractionLoss = { 0.05f, 0.25f, 0.6f };
        static DeviationCallback sDeviationCallback = null;
        static IntPtr sDeviationModel = IntPtr.Zero;

        [MonoPInvokeCallback(typeof(DeviationCallback))]
        static float EvaluateDeviation(float angle, int band, IntPtr userData)
        {
            return 1.0f / (1.0f + kDiffractionLoss[Mathf.Clamp(band, 0, kDiffractionLoss.Length - 1)] * angle);
        }

        static IntPtr GetDeviationModel()
        {
            if (sDeviationModel == IntPtr.Zero) // allocated once, kept for the whole session (the native side reads it)
            {
                sDeviationCallback = EvaluateDeviation;
                var model = new DeviationModel { type = DeviationModelType.Callback, callback = sDeviationCallback, userData = IntPtr.Zero };
                sDeviationModel = Marshal.AllocHGlobal(Marshal.SizeOf<DeviationModel>());
                Marshal.StructureToPtr(model, sDeviationModel, false);
            }
            return sDeviationModel;
        }

        public void SetInputs(SimulationFlags flags)
        {
            if (mAudioSource != null && mAudioSource.clip != mAttenuationClip && mCurveAttenuationModel.type == DistanceAttenuationModelType.Callback)
                RefreshAttenuationData();

            var listener = SteamAudioManager.GetSteamAudioListener();

            var inputs = new SimulationInputs { };
            inputs.source.origin = Common.ConvertVector(transform.position);
            inputs.source.ahead = Common.ConvertVector(transform.forward);
            inputs.source.up = Common.ConvertVector(transform.up);
            inputs.source.right = Common.ConvertVector(transform.right);

            if (mSettings.audioEngine == AudioEngineType.Unity &&
                distanceAttenuation &&
                distanceAttenuationInput == DistanceAttenuationInput.CurveDriven &&
                reflections &&
                useDistanceCurveForReflections)
            {
                inputs.distanceAttenuationModel = mCurveAttenuationModel;
            }
            else if (pathing && distanceAttenuationInput == DistanceAttenuationInput.CurveDriven)
            {
                inputs.distanceAttenuationModel = mCurveAttenuationModel;
            }
            else
            {
                inputs.distanceAttenuationModel.type = DistanceAttenuationModelType.Default;
            }

            inputs.airAbsorptionModel.type = AirAbsorptionModelType.Default;
            inputs.directivity.dipoleWeight = dipoleWeight;
            inputs.directivity.dipolePower = dipolePower;
            inputs.occlusionType = occlusionType;
            inputs.occlusionRadius = occlusionRadius;
            inputs.numOcclusionSamples = occlusionSamples;
            inputs.numTransmissionRays = maxTransmissionSurfaces;
            inputs.reverbScaleLow = 1.0f;
            inputs.reverbScaleMid = 1.0f;
            inputs.reverbScaleHigh = 1.0f;
            inputs.hybridReverbTransitionTime = mSettings.hybridReverbTransitionTime;
            inputs.hybridReverbOverlapPercent = mSettings.hybridReverbOverlapPercent / 100.0f;
            inputs.baked = (reflectionsType != ReflectionsType.Realtime) ? Bool.True : Bool.False;
            inputs.pathingProbes = (pathingProbeBatch != null) ? pathingProbeBatch.GetProbeBatch() : IntPtr.Zero;
            inputs.visRadius = mSettings.bakingVisibilityRadius;
            inputs.visThreshold = mSettings.bakingVisibilityThreshold;
            inputs.visRange = mSettings.bakingVisibilityRange;
            inputs.pathingOrder = mSettings.realTimeAmbisonicOrder;
            inputs.enableValidation = pathValidation ? Bool.True : Bool.False;
            inputs.findAlternatePaths = findAlternatePaths ? Bool.True : Bool.False;
            inputs.deviationModel = GetDeviationModel(); // PROJECT PATCH, see GetDeviationModel

            if (reflectionsType == ReflectionsType.BakedStaticSource)
            {
                if (currentBakedSource != null)
                {
                    inputs.bakedDataIdentifier = currentBakedSource.GetBakedDataIdentifier();
                }
            }
            else if (reflectionsType == ReflectionsType.BakedStaticListener)
            {
                if (listener != null && listener.currentBakedListener != null)
                {
                    inputs.bakedDataIdentifier = listener.currentBakedListener.GetBakedDataIdentifier();
                }
            }

            inputs.flags = SimulationFlags.Direct;
            if (reflections)
            {
                if ((reflectionsType == ReflectionsType.Realtime) ||
                    (reflectionsType == ReflectionsType.BakedStaticSource && currentBakedSource != null) ||
                    (reflectionsType == ReflectionsType.BakedStaticListener && listener != null && listener.currentBakedListener != null))
                {
                    inputs.flags = inputs.flags | SimulationFlags.Reflections;
                }
            }
            if (pathing)
            {
                if (pathingProbeBatch == null)
                {
                    pathing = false;
                    if (!pathingProbeBatchFromScript) // PROJECT PATCH, see pathingProbeBatchFromScript
                        Debug.LogWarningFormat("Pathing probe batch not set, disabling pathing for source {0}.", gameObject.name);
                }
                else
                {
                    inputs.flags = inputs.flags | SimulationFlags.Pathing;
                }
            }

            inputs.directFlags = 0;
            if (distanceAttenuation)
                inputs.directFlags = inputs.directFlags | DirectSimulationFlags.DistanceAttenuation;
            if (airAbsorption)
                inputs.directFlags = inputs.directFlags | DirectSimulationFlags.AirAbsorption;
            if (directivity)
                inputs.directFlags = inputs.directFlags | DirectSimulationFlags.Directivity;
            if (occlusion)
                inputs.directFlags = inputs.directFlags | DirectSimulationFlags.Occlusion;
            if (transmission)
                inputs.directFlags = inputs.directFlags | DirectSimulationFlags.Transmission;
            if (!isActiveAndEnabled)
                inputs.directFlags = 0; // PROJECT PATCH: in the pool (still in the simulator, see mAddedAtCommit): nothing to compute

            // PROJECT PATCH, see mAddedAtCommit: the pathing outputs are this source's once a pathing run with these inputs ends
            if ((flags & SimulationFlags.Pathing) != 0)
            {
                mPathingInputsSent = IsInSimulator && (inputs.flags & SimulationFlags.Pathing) != 0;
                if (!mPathingInputsSent)
                    mPathingSimulated = false;
            }

            mSource.SetInputs(flags, inputs);
        }

        public SimulationOutputs GetOutputs(SimulationFlags flags)
        {
            return mSource.GetOutputs(flags);
        }

        public Source GetSource()
        {
            return mSource;
        }

        public void UpdateOutputs(SimulationFlags flags)
        {
            var outputs = mSource.GetOutputs(flags);

            if (SteamAudioSettings.Singleton.audioEngine == AudioEngineType.Unity &&
                ((flags & SimulationFlags.Direct) != 0))
            {
                if (distanceAttenuation && distanceAttenuationInput == DistanceAttenuationInput.PhysicsBased)
                {
                    distanceAttenuationValue = outputs.direct.distanceAttenuation;
                }

                if (airAbsorption && airAbsorptionInput == AirAbsorptionInput.SimulationDefined)
                {
                    airAbsorptionLow = outputs.direct.airAbsorptionLow;
                    airAbsorptionMid = outputs.direct.airAbsorptionMid;
                    airAbsorptionHigh = outputs.direct.airAbsorptionHigh;
                }

                if (directivity && directivityInput == DirectivityInput.SimulationDefined)
                {
                    directivityValue = outputs.direct.directivity;
                }

                if (occlusion && occlusionInput == OcclusionInput.SimulationDefined)
                {
                    occlusionValue = outputs.direct.occlusion;
                }

                if (transmission && transmissionInput == TransmissionInput.SimulationDefined)
                {
                    transmissionLow = outputs.direct.transmissionLow;
                    transmissionMid = outputs.direct.transmissionMid;
                    transmissionHigh = outputs.direct.transmissionHigh;
                }
            }

            if (pathing && ((flags & SimulationFlags.Pathing) != 0))
            {
                outputs.pathing.eqCoeffsLow = Mathf.Max(0.1f, outputs.pathing.eqCoeffsLow);
                outputs.pathing.eqCoeffsMid = Mathf.Max(0.1f, outputs.pathing.eqCoeffsMid);
                outputs.pathing.eqCoeffsHigh = Mathf.Max(0.1f, outputs.pathing.eqCoeffsHigh);
            }

            // PROJECT PATCH, see mAddedAtCommit. Direct: the manager has just set this source's inputs (where it is now)
            // and run the direct simulation. Rendered at once, not at the next Update
            bool simulated = false;
            if ((flags & SimulationFlags.Direct) != 0 && !mDirectSimulated && IsInSimulator)
                simulated = mDirectSimulated = true;
            if ((flags & SimulationFlags.Pathing) != 0 && !mPathingSimulated && mPathingInputsSent)
                simulated = mPathingSimulated = true;
            if (simulated && isActiveAndEnabled && mAudioEngineSource != null)
                mAudioEngineSource.UpdateParameters(this);
        }

        void InitializeDeformedSphereMesh(int nPhi, int nTheta)
        {
            var dPhi = (2.0f * Mathf.PI) / nPhi;
            var dTheta = Mathf.PI / nTheta;

            mSphereVertices = new UnityEngine.Vector3[nPhi * nTheta];
            var index = 0;
            for (var i = 0; i < nPhi; ++i)
            {
                var phi = i * dPhi;
                for (var j = 0; j < nTheta; ++j)
                {
                    var theta = (j * dTheta) - (0.5f * Mathf.PI);

                    var x = Mathf.Cos(theta) * Mathf.Sin(phi);
                    var y = Mathf.Sin(theta);
                    var z = Mathf.Cos(theta) * -Mathf.Cos(phi);

                    var vertex = new UnityEngine.Vector3(x, y, z);

                    mSphereVertices[index++] = vertex;
                }
            }

            mDeformedSphereVertices = new UnityEngine.Vector3[nPhi * nTheta];
            Array.Copy(mSphereVertices, mDeformedSphereVertices, mSphereVertices.Length);

            var indices = new int[6 * nPhi * (nTheta - 1)];
            index = 0;
            for (var i = 0; i < nPhi; ++i)
            {
                for (var j = 0; j < nTheta - 1; ++j)
                {
                    var i0 = i * nTheta + j;
                    var i1 = i * nTheta + (j + 1);
                    var i2 = ((i + 1) % nPhi) * nTheta + (j + 1);
                    var i3 = ((i + 1) % nPhi) * nTheta + j;

                    indices[index++] = i0;
                    indices[index++] = i1;
                    indices[index++] = i2;
                    indices[index++] = i0;
                    indices[index++] = i2;
                    indices[index++] = i3;
                }
            }

            mDeformedSphereMesh = new Mesh();
            mDeformedSphereMesh.vertices = mDeformedSphereVertices;
            mDeformedSphereMesh.triangles = indices;
            mDeformedSphereMesh.RecalculateNormals();
        }

        void DeformSphereMesh()
        {
            for (var i = 0; i < mSphereVertices.Length; ++i)
            {
                mDeformedSphereVertices[i] = DeformedVertex(mSphereVertices[i]);
            }

            mDeformedSphereMesh.vertices = mDeformedSphereVertices;
        }

        UnityEngine.Vector3 DeformedVertex(UnityEngine.Vector3 vertex)
        {
            var cosine = vertex.z;
            var r = Mathf.Pow(Mathf.Abs((1.0f - dipoleWeight) + dipoleWeight * cosine), dipolePower);
            var deformedVertex = vertex;
            deformedVertex.Scale(new UnityEngine.Vector3(r, r, r));
            return deformedVertex;
        }

        [MonoPInvokeCallback(typeof(DistanceAttenuationCallback))]
        public static float EvaluateDistanceCurve(float distance, IntPtr userData)
        {
            var target = (SteamAudioSource) GCHandle.FromIntPtr(userData).Target;

            var rMin = target.mAttenuationData.minDistance;
            var rMax = target.mAttenuationData.maxDistance;

            switch (target.mAttenuationData.rolloffMode)
            {
                case AudioRolloffMode.Logarithmic:
                    if (distance < rMin)
                        return 1.0f;
                    else if (distance > rMax)
                        return 0.0f;
                    else
                        return rMin / distance;

                case AudioRolloffMode.Linear:
                    if (distance < rMin)
                        return 1.0f;
                    else if (distance > rMax)
                        return 0.0f;
                    else
                        return (rMax - distance) / (rMax - rMin);

                case AudioRolloffMode.Custom:
#if UNITY_2018_1_OR_NEWER
                    return target.mAttenuationData.curve.Evaluate(distance / rMax);
#else
                    if (distance < rMin)
                        return 1.0f;
                    else if (distance > rMax)
                        return 0.0f;
                    else
                        return rMin / distance;
#endif

                default:
                    return 0.0f;
            }
        }
#endif
    }
}
