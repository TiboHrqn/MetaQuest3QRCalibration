using System.Collections.Generic;
using UnityEngine;
using Meta.XR.MRUtilityKit;
using Meta.XR;

public class QRCodeHandler : MonoBehaviour
{
    public GameObject _cubePrefab;

    private Dictionary<int, (MRUKTrackable trackable, QRCodeType type)> _activeQRCodeDict 
    = new Dictionary<int, (MRUKTrackable, QRCodeType)>();

    private Dictionary<int, GameObject> _spawnedCubes = new Dictionary<int, GameObject>();

    private readonly Dictionary<QRCodeType, Color> _typeColors = new Dictionary<QRCodeType, Color>()
    {
        { QRCodeType.Origin, Color.yellow },
        { QRCodeType.Calibration, Color.blue },
        { QRCodeType.Object, Color.green },
        { QRCodeType.Unknown, Color.red }
    };

    private CalibrationManager _calibrationManager;

    public void OnTrackableAdded(MRUKTrackable trackable)
{
    if (trackable == null || trackable.TrackableType != OVRAnchor.TrackableType.QRCode)
        return;

    var (type, qrId) = GetQRCodeInfo(trackable.MarkerPayloadString);

    SpawnCube(trackable, type, qrId);

    _activeQRCodeDict[qrId] = (trackable, type);
}

    public void OnTrackableRemoved(MRUKTrackable trackable)
{
    if (trackable == null || trackable.TrackableType != OVRAnchor.TrackableType.QRCode)
        return;

    var (_, qrId) = GetQRCodeInfo(trackable.MarkerPayloadString);
    if (qrId == -1)
        return;

    if (_spawnedCubes.ContainsKey(qrId))
    {
        Destroy(_spawnedCubes[qrId]);
        _spawnedCubes.Remove(qrId);
    }

    _activeQRCodeDict.Remove(qrId);
}

private void Start()
    {
        _calibrationManager = CalibrationManager.Instance;
    }

private void Update()
{
    foreach (var kvp in _activeQRCodeDict)
    {
        int id = kvp.Key;
        MRUKTrackable trackable = kvp.Value.trackable;
        QRCodeType type = kvp.Value.type;

        if (trackable == null || !trackable.IsTracked)
            continue;

        switch (type)
        {
            case QRCodeType.Origin:
                _calibrationManager.NotifyOriginPoint(id, trackable.transform);
                break;

            case QRCodeType.Calibration:
                _calibrationManager.NotifyCalibrationPoint(id, trackable.transform);
                break;
        }
    }
}

    private (QRCodeType, int) GetQRCodeInfo(string qrData)
    {
        if (string.IsNullOrEmpty(qrData))
            return (QRCodeType.Unknown, -1);

        try
        {
            CalibrationQR data = JsonUtility.FromJson<CalibrationQR>(qrData);

            if (data != null)
            {
                QRCodeType type;
                switch (data.type.ToLower())
                {
                    case "origin": type = QRCodeType.Origin; break;
                    case "calibration": type = QRCodeType.Calibration; break;
                    case "object": type = QRCodeType.Object; break;
                    default: type = QRCodeType.Unknown; break;
                }
                return (type, data.id);
            }
        }
        catch
        {
            Debug.LogWarning("QR code détecté mais payload non reconnu.");
        }

        return (QRCodeType.Unknown, -1);
    }

    private void SpawnCube(MRUKTrackable trackable, QRCodeType type, int qrId)
    {
        if (_cubePrefab == null) return;

        Transform qrTransform = trackable.transform;

        float width = 0.1f;
        float height = 0.1f;
        Vector3 localCenter = Vector3.zero;

        if (trackable.PlaneRect.HasValue)
        {
            Rect rect = trackable.PlaneRect.Value;
            width = rect.width;
            height = rect.height;
            localCenter = new Vector3(rect.center.x, rect.center.y, 0f);
        }

        GameObject cube = Instantiate(_cubePrefab, qrTransform.position, qrTransform.rotation);
        cube.transform.localScale = new Vector3(width, Mathf.Min(width, height), height);

        Vector3 worldCenter = qrTransform.TransformPoint(localCenter);
        float offset = cube.transform.localScale.y * 0.5f;
        cube.transform.position = worldCenter + qrTransform.forward * offset;

        cube.transform.SetParent(qrTransform, true);

        Renderer renderer = cube.GetComponent<Renderer>();
        if (renderer != null && _typeColors.ContainsKey(type))
            renderer.material.color = _typeColors[type];

        if (!_spawnedCubes.ContainsKey(qrId))
            _spawnedCubes.Add(qrId, cube);
    }
}

[System.Serializable]
public class CalibrationQR
{
    public string type;
    public int id;
}

public enum QRCodeType
{
    Origin,
    Calibration,
    Object,
    Unknown
}