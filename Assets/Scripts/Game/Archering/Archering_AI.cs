using UnityEngine;
using System.Collections.Generic;
using UnityEngine;

// 혼자 하기 모드에서 Stone.Start()가 AI 진영 스톤에 자동으로 붙여 줍니다.
// 난이도: 쉬움
public class Archering_AI : MonoBehaviour
{
    // ---- 난이도: 쉬움 ----
    const float firstThinkDelay = 1.5f;      // 스톤이 나온 뒤 움직이기 전 대기
    const float minAimTime = 0.8f;           // 최소 조준 시간
    const float settleMin = 0.4f;            // 각도 맞춘 뒤 확정 전 뜸 들이기(최소)
    const float settleMax = 0.9f;            // (최대)
    const float angleNoise = 6f;             // 각도 오차(±도)
    const float powerNoise = 0.12f;          // 힘 오차(±비율)
    const float defaultDistAtFullPower = 25f; // 보정값이 없을 때 힘 100%의 이동 거리 추정
    const float aimDeadZone = 0.5f;          // 이 각도 이내면 조준 완료
    const float defaultExponent = 1.5f;      // 기록이 부족할 때 쓰는 기본 곡선 (거리 = c × 힘^지수)
    const float estimateError = 0.12f;       // 추정 오차(±) - 클수록 부정확

    private enum Phase { Wait, Aim, Settle, Charge, Done }
    private Phase phase = Phase.Wait;

    private Stone stone;
    private float startAt;
    private float aimStartTime;
    private float settleEnd;
    private float targetAngle;
    private float targetRatio;
    private float prevRatio = float.NaN;

    public void Init(Stone s)
    {
        stone = s;
        startAt = Time.time + firstThinkDelay;
    }

    void Update()
    {
        if (stone == null) return;

        Archering_GameManager gm = Archering_GameManager.Instance;
        if (gm == null || gm.isPaused)
        {
            stone.aiAimInput = 0f;
            return;
        }

        switch (phase)
        {
            case Phase.Wait:
                if (Time.time < startAt) return;
                if (!CanAimNow()) return;
                PickAimAngle();
                aimStartTime = Time.time;
                phase = Phase.Aim;
                break;

            case Phase.Aim:
                if (!CanAimNow())
                {
                    stone.aiAimInput = 0f;
                    return;
                }
                DriveAim();
                break;

            case Phase.Settle:
                stone.aiAimInput = 0f;
                if (Time.time < settleEnd) return;
                if (!CanAimNow()) return;

                PickTargetRatio();
                prevRatio = float.NaN;
                stone.aiPressRequest = true;     // Ready -> Charging
                phase = Phase.Charge;
                break;

            case Phase.Charge:
                if (!stone.IsChargingState) return;
                if (!stone.IsMyTurnNow()) return;
                if (Archering_CameraManager.Instance != null && Archering_CameraManager.Instance.isUpCam) return;

                float cur = stone.CurrentForceRatio;
                // 게이지가 목표 값을 지나는 순간 발사
                if (!float.IsNaN(prevRatio) && (prevRatio - targetRatio) * (cur - targetRatio) <= 0f)
                {
                    stone.aiPressRequest = true; // Charging -> 발사
                    phase = Phase.Done;
                    enabled = false;
                }
                prevRatio = cur;
                break;
        }
    }

    // 지금 조준/확정을 할 수 있는 상태인가
    private bool CanAimNow()
    {
        if (!stone.IsReadyState || !stone.HasArrow || !stone.IsMyTurnNow()) return false;
        if (Archering_CameraManager.Instance != null && Archering_CameraManager.Instance.isUpCam) return false;
        return true;
    }

    // 과녁 중심을 향하는 각도 + 오차
    private void PickAimAngle()
    {
        Transform center = Archering_GameManager.Instance.centerPoint;
        float max = stone.MaxAngle;

        if (center == null)
        {
            targetAngle = 0f;
            return;
        }

        Vector3 to = center.position - stone.transform.position;
        to.y = 0f;

        float bestAngle = 0f;
        float bestDiff = float.MaxValue;
        for (float a = -max; a <= max; a += 0.5f)
        {
            float diff = Vector3.Angle(stone.AngleToDirection(a), to);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                bestAngle = a;
            }
        }

        targetAngle = Mathf.Clamp(bestAngle + Random.Range(-angleNoise, angleNoise), -max, max);
    }

    // 목표 각도로 천천히 회전(아날로그 스틱처럼 가까워질수록 느리게)
    private void DriveAim()
    {
        float diff = targetAngle - stone.CurrentAngle;

        if (Mathf.Abs(diff) > aimDeadZone)
        {
            // Stone은 currentAngle -= input * speed * dt 이므로 부호가 반대
            stone.aiAimInput = -Mathf.Sign(diff) * Mathf.Clamp(Mathf.Abs(diff) / 6f, 0.35f, 1f);
        }
        else
        {
            stone.aiAimInput = 0f;

            if (Time.time - aimStartTime >= minAimTime)
            {
                settleEnd = Time.time + Random.Range(settleMin, settleMax);
                phase = Phase.Settle;
            }
        }
    }

    // 과녁까지의 거리로 목표 힘 비율 계산 (지난 던지기 기록으로 추정)
    private void PickTargetRatio()
    {
        Transform center = Archering_GameManager.Instance.centerPoint;
        float dist = 10f;
        if (center != null)
        {
            Vector3 d = center.position - stone.transform.position;
            d.y = 0f;
            dist = d.magnitude;
        }

        float r = EstimateRatio(dist) + Random.Range(-powerNoise, powerNoise);
        targetRatio = Mathf.Clamp(r, 0.15f, 1f);

        Debug.Log($"[Archering AI] 거리 {dist:F1} -> 목표 힘 {targetRatio:F2} (기록 {Stone.throwSamples.Count}개)");
    }

    // 지난 기록에서 "거리 = c × 힘^p" 곡선을 대충 맞춰서, 원하는 거리에 필요한 힘을 구함
    private float EstimateRatio(float dist)
    {
        List<Vector2> s = Stone.throwSamples;
        float p = defaultExponent;
        float c = defaultDistAtFullPower;

        int n = s.Count;
        if (n >= 1)
        {
            float meanR = 0f, meanD = 0f;
            foreach (Vector2 v in s)
            {
                meanR += Mathf.Log(v.x);
                meanD += Mathf.Log(v.y);
            }
            meanR /= n;
            meanD /= n;

            // 힘이 서로 다른 기록이 2개 이상일 때만 지수를 새로 추정
            if (n >= 2)
            {
                float varR = 0f, cov = 0f;
                foreach (Vector2 v in s)
                {
                    float dr = Mathf.Log(v.x) - meanR;
                    varR += dr * dr;
                    cov += dr * (Mathf.Log(v.y) - meanD);
                }
                if (varR / n > 0.02f) p = Mathf.Clamp(cov / varR, 0.8f, 2.5f);
            }

            c = Mathf.Exp(meanD - p * meanR);
        }

        // 너무 정확하지 않게
        c *= Random.Range(1f - estimateError, 1f + estimateError);

        return Mathf.Pow(Mathf.Max(dist, 0.1f) / c, 1f / p);
    }
}