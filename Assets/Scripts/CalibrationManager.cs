using UnityEngine;
using System;
using System.Collections.Generic;

public class CalibrationManager : MonoBehaviour
{
    private static CalibrationManager _instance = null;
    public static CalibrationManager Instance => _instance;

    [SerializeField] private GameObject _xrParent;
    [SerializeField] private int _calibrationPointsRequired;

    [SerializeField] private float _maxPositionError = 0.05f;
    [SerializeField] private float _maxRotationError = 5f;

    private (int id, Transform transform)? _originPoint = null;

    private Dictionary<int, Transform> _calibrationPoints = new Dictionary<int, Transform>();

    private Dictionary<int, (Vector3 position, Quaternion rotation)> _expectedCalibrationPointsPosRot
        = new Dictionary<int, (Vector3, Quaternion)>();

    private Transform _pointsContainer;

    private bool IsCalibrationReady =>
        _originPoint.HasValue &&
        _originPoint.Value.transform != null &&
        _calibrationPoints.Count >= _calibrationPointsRequired;

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;

        if (_xrParent != null)
        {
            GameObject container = new GameObject("CalibrationPoints");
            container.transform.SetParent(_xrParent.transform);
            _pointsContainer = container.transform;
        }
    }

    public void NotifyOriginPoint(int id, Transform worldTransform)
    {
        _originPoint = GetOrCreateOriginPoint(id);

        UpdatePoint(_originPoint.Value.transform, worldTransform);

        if (IsCalibrationReady)
        {
            if (!IsDeltaAcceptable(_originPoint.Value.transform, Vector3.zero, Quaternion.identity))
            {
                CalibrateOrigin();
            }
        }
    }

    public void NotifyCalibrationPoint(int id, Transform worldTransform)
    {
        Transform point = GetOrCreateCalibrationPoint(id);

        UpdatePoint(point, worldTransform);

        if (!_calibrationPoints.ContainsKey(id))
        {
            _calibrationPoints.Add(id, point);
        }

        if (IsCalibrationReady)
        {
            if (!_expectedCalibrationPointsPosRot.ContainsKey(id))
            {
                CaptureCalibrationPointsPosRot();
            }

            var expected = _expectedCalibrationPointsPosRot[id];

            Vector3 targetWorldPos = _originPoint.Value.transform.TransformPoint(expected.position);
            Quaternion targetWorldRot = _originPoint.Value.transform.rotation * expected.rotation;

            if (!IsDeltaAcceptable(point, targetWorldPos, targetWorldRot))
            {
                Calibrate(point, targetWorldPos, targetWorldRot);
            }
        }
    }

    private (int id, Transform transform) GetOrCreateOriginPoint(int id)
    {
        if (_originPoint.HasValue && _originPoint.Value.id == id)
        {
            return _originPoint.Value;
        }

        GameObject go = new GameObject($"OriginPoint_{id}");
        go.transform.SetParent(_pointsContainer, true);

        return (id, go.transform);
    }

    private Transform GetOrCreateCalibrationPoint(int id)
    {
        if (_calibrationPoints.TryGetValue(id, out Transform existing))
        {
            return existing;
        }

        GameObject go = new GameObject($"CalibrationPoint_{id}");
        go.transform.SetParent(_pointsContainer, true);

        return go.transform;
    }

    private void UpdatePoint(Transform target, Transform source)
    {
        if (target == null || source == null)
            return;

        target.position = source.position;
        target.rotation = source.rotation;
    }

    private void Calibrate(Transform pointTransform, Vector3 targetPosition, Quaternion targetRotation)
    {
        if (pointTransform == null || _xrParent == null)
            return;

        _xrParent.transform.rotation = targetRotation * Quaternion.Inverse(pointTransform.rotation) * _xrParent.transform.rotation;

        Vector3 worldOffset = targetPosition - pointTransform.position;
        _xrParent.transform.position += worldOffset;
    }

    private void CalibrateOrigin()
    {
        if (!_originPoint.HasValue) return;

        Calibrate(_originPoint.Value.transform, Vector3.zero, Quaternion.identity);
    }

    private bool IsDeltaAcceptable(Transform pointTransform, Vector3 targetPosition, Quaternion targetRotation)
    {
        float positionError = Vector3.Distance(pointTransform.position, targetPosition);
        float rotationError = Quaternion.Angle(pointTransform.rotation, targetRotation);

        return positionError <= _maxPositionError && rotationError <= _maxRotationError;
    }

    private void CaptureCalibrationPointsPosRot()
{
    _expectedCalibrationPointsPosRot.Clear();

    if (!_originPoint.HasValue)
        return;

    Transform origin = _originPoint.Value.transform;

    foreach (var kvp in _calibrationPoints)
    {
        int id = kvp.Key;
        Transform pointTransform = kvp.Value;

        if (pointTransform != null)
        {
            Vector3 localPos = origin.InverseTransformPoint(pointTransform.position);
            Quaternion localRot = Quaternion.Inverse(origin.rotation) * pointTransform.rotation;

            _expectedCalibrationPointsPosRot[id] = (localPos, localRot);
        }
    }
}
}


