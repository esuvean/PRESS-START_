using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections;

public class Minigame3_MashButton : MinigameBase
{
    [Header("UI References")]
    public RectTransform[] slotTransforms;
    public RectTransform[] pieceTransforms;
    public TextMeshProUGUI[] slotSilhouettes;

    public Button fullStartButton;

    public TextMeshProUGUI failText;       // 실수 X 회
    public TextMeshProUGUI piecesText;     // PIECES X / N
    public TextMeshProUGUI hintText;       // 하단 힌트 텍스트
    public TextMeshProUGUI timerText;      // 우상단 타이머 (TIME 00:00)

    [Header("Settings")]
    public float snapDistance = 100f;      // 슬롯 흡착 인식 거리
    public Vector3 escapeOffset = new Vector3(120f, 60f, 0f); // 마지막 조각 최초 탈출 오프셋

    [Header("T Button Flee Settings")]
    public float fleeSpeed = 350f;         // T 버튼 랜덤 도망 속도
    public float fleeRadius = 200f;        // T 버튼 도망 반경 범위

    // 내부 상태 변수
    private Vector3[] initialPiecePositions;
    private bool[] isPlaced;
    private int failCount = 0;
    private bool hasEscapedOnce = false;
    private bool isButtonCompleted = false;

    // ★ [T 버튼 도망 상태 변수]
    private bool isTButtonMoving = false;   // 랜덤 이동 활성화 여부
    private bool isBeingDragged = false;    // 플레이어가 드래그 중인지 여부
    private Vector3 fleeTargetPos;          // 랜덤 목표 위치

    // ★ [조각 ↔ 슬롯 연결 정보]
    // 같은 글자(T 두 개)는 아무 T 자리에나 들어갈 수 있게, 어느 조각이 어느 칸에 들어갔는지 따로 기억
    private int[] pieceSlot;                // 조각 i가 들어간 슬롯 번호 (-1 = 아직 안 들어감)
    private bool[] slotFilled;              // 슬롯이 이미 차 있는지
    private int fleeingIndex = -1;          // 지금 도망 다니는 조각 (마지막으로 넣은 조각)
    private int fleeSlotIndex = -1;         // 도망 다니는 조각이 원래 있던 칸 (그 주변을 맴돎)
    private static readonly string[] Letters = { "S", "T", "A", "R", "T" };

    // 타이머 관리 변수
    private float remainingTime;
    private float elapsedTime = 0f;

    private void Start()
    {
        if (!isGameActive)
        {
            StartMinigame();
        }
    }

    public override void StartMinigame()
    {
        base.StartMinigame();
        gameName = "조각난 시작";
        instruction = "흩어진 버튼 조각을 드래그해 'START' 버튼을 완성하세요.";

        int pieceCount = pieceTransforms != null ? pieceTransforms.Length : 5;

        failCount = 0;
        elapsedTime = 0f;
        remainingTime = timeLimit;

        hasEscapedOnce = false;
        isButtonCompleted = false;
        isTButtonMoving = false;
        isBeingDragged = false;

        // 개수에 맞게 배열 크기 동적 생성
        initialPiecePositions = new Vector3[pieceCount];
        isPlaced = new bool[pieceCount];
        pieceSlot = new int[pieceCount];
        slotFilled = new bool[slotTransforms != null ? slotTransforms.Length : pieceCount];
        fleeingIndex = -1;
        fleeSlotIndex = -1;

        for (int i = 0; i < pieceCount; i++)
        {
            if (pieceTransforms[i] != null)
            {
                if (initialPiecePositions[i] == Vector3.zero)
                {
                    initialPiecePositions[i] = pieceTransforms[i].position;
                }
                else
                {
                    pieceTransforms[i].position = initialPiecePositions[i];
                }
                pieceTransforms[i].gameObject.SetActive(true);
            }

            if (slotTransforms != null && i < slotTransforms.Length && slotTransforms[i] != null)
            {
                slotTransforms[i].gameObject.SetActive(true);
            }

            isPlaced[i] = false;
            pieceSlot[i] = -1;
        }

        // 통합 완성 버튼 초기화
        if (fullStartButton != null)
        {
            fullStartButton.gameObject.SetActive(false);
            fullStartButton.onClick.RemoveAllListeners();
            fullStartButton.onClick.AddListener(OnFullStartButtonClicked);
        }

        SetupDragEvents();
        UpdateUI();
        UpdateSilhouettes();
    }

    private void SetupDragEvents()
    {
        if (pieceTransforms == null) return;

        for (int i = 0; i < pieceTransforms.Length; i++)
        {
            if (pieceTransforms[i] == null) continue;

            EventTrigger trigger = pieceTransforms[i].GetComponent<EventTrigger>();
            if (trigger == null)
            {
                trigger = pieceTransforms[i].gameObject.AddComponent<EventTrigger>();
            }

            trigger.triggers.Clear();

            int index = i;

            // 드래그 시작
            EventTrigger.Entry entryBegin = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            entryBegin.callback.AddListener((data) => { OnBeginDragPiece(index, (PointerEventData)data); });
            trigger.triggers.Add(entryBegin);

            // 드래그 중
            EventTrigger.Entry entryDrag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            entryDrag.callback.AddListener((data) => { OnDragPiece(index, (PointerEventData)data); });
            trigger.triggers.Add(entryDrag);

            // 드래그 종료
            EventTrigger.Entry entryEnd = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            entryEnd.callback.AddListener((data) => { OnEndDragPiece(index, (PointerEventData)data); });
            trigger.triggers.Add(entryEnd);
        }
    }

    private void OnBeginDragPiece(int index, PointerEventData data)
    {
        if (!isGameActive || isButtonCompleted) return;
        if (isPlaced[index]) return;

        // ★ 도망 다니는 조각을 잡으면 이동 일시정지
        if (index == fleeingIndex && isTButtonMoving)
        {
            isBeingDragged = true;
        }

        pieceTransforms[index].SetAsLastSibling();
    }

    private void OnDragPiece(int index, PointerEventData data)
    {
        if (!isGameActive || isButtonCompleted) return;
        if (isPlaced[index]) return;

        pieceTransforms[index].position = data.position;
    }

    private void OnEndDragPiece(int index, PointerEventData data)
    {
        if (!isGameActive || isButtonCompleted) return;
        if (isPlaced[index]) return;

        // ★ 손을 뗐을 때 드래그 상태 해제
        if (index == fleeingIndex && isTButtonMoving)
        {
            isBeingDragged = false;
        }

        Vector2 dropPos = pieceTransforms[index].position;

        // 같은 글자이면서 비어 있는 칸 중 가장 가까운 칸 찾기
        // (T 조각은 2번째 T 자리든 5번째 T 자리든 아무 데나 들어감)
        int bestSlot = -1;
        float bestDist = float.MaxValue;
        bool droppedNearWrongSlot = false;
        float nearestMatchDist = float.MaxValue;

        for (int j = 0; j < slotTransforms.Length; j++)
        {
            if (slotTransforms[j] == null) continue;

            float d = Vector2.Distance(dropPos, slotTransforms[j].position);
            bool sameLetter = GetLetter(j) == GetLetter(index);

            if (sameLetter && !slotFilled[j])
            {
                if (d < nearestMatchDist) nearestMatchDist = d;

                if (d <= snapDistance && d < bestDist)
                {
                    bestDist = d;
                    bestSlot = j;
                }
            }
            else if (d < snapDistance)
            {
                droppedNearWrongSlot = true;
            }
        }

        if (bestSlot >= 0)
        {
            SnapPieceToSlot(index, bestSlot);
        }
        else
        {
            if (index == fleeingIndex && isTButtonMoving)
            {
                // 도망 다니던 조각은 제자리로 안 돌아가고 계속 도망침
                SetNewFleeTarget(fleeSlotIndex);
            }
            else
            {
                ReturnPieceToInitial(index);
            }

            if (droppedNearWrongSlot || nearestMatchDist < snapDistance * 2f)
            {
                failCount++;
                UpdateSilhouettes();
                UpdateUI();
            }
        }
    }

    private string GetLetter(int i)
    {
        return i >= 0 && i < Letters.Length ? Letters[i] : "";
    }

    private void SnapPieceToSlot(int index, int slot)
    {
        pieceTransforms[index].position = slotTransforms[slot].position;
        isPlaced[index] = true;
        pieceSlot[index] = slot;
        slotFilled[slot] = true;

        // 조각이 칸에 '탁' 끼워지는 소리
        GameSfx.Play("piece_place", 0.8f);

        // ★ 도망 다니던 조각을 잡아 넣으면 도망 모드 종료
        if (index == fleeingIndex)
        {
            isTButtonMoving = false;
            isBeingDragged = false;
        }

        CheckAssemblyProgress(index);
    }

    private void ReturnPieceToInitial(int index)
    {
        pieceTransforms[index].position = initialPiecePositions[index];
    }

    private void CheckAssemblyProgress(int lastPlacedIndex)
    {
        int placedCount = GetPlacedCount();
        int totalCount = pieceTransforms != null ? pieceTransforms.Length : 5;
        UpdateUI();

        if (placedCount == totalCount)
        {
            if (!hasEscapedOnce)
            {
                StartCoroutine(EscapeLastPieceRoutine(lastPlacedIndex));
            }
            else
            {
                CompleteButtonMerger();
            }
        }
    }

    // ★ 마지막으로 넣은 조각(어떤 글자든)이 칸에서 튀어나와 도망 다님
    private IEnumerator EscapeLastPieceRoutine(int lastIndex)
    {
        yield return new WaitForSeconds(0.15f);

        hasEscapedOnce = true;
        fleeingIndex = lastIndex;
        fleeSlotIndex = pieceSlot[lastIndex];

        // 들어갔던 칸을 다시 비움
        isPlaced[lastIndex] = false;
        if (fleeSlotIndex >= 0) slotFilled[fleeSlotIndex] = false;
        pieceSlot[lastIndex] = -1;
        UpdateUI();

        Vector3 targetEscapePos = slotTransforms[fleeSlotIndex].position + escapeOffset;
        float elapsed = 0f;
        Vector3 startPos = pieceTransforms[lastIndex].position;

        while (elapsed < 0.35f)
        {
            elapsed += Time.deltaTime;
            pieceTransforms[lastIndex].position = Vector3.Lerp(startPos, targetEscapePos, elapsed / 0.35f);
            yield return null;
        }

        pieceTransforms[lastIndex].position = targetEscapePos;

        // ★ 탈출 후 즉시 우왕좌왕 랜덤 이동 시작!
        SetNewFleeTarget(fleeSlotIndex);
        isTButtonMoving = true;

        if (hintText != null)
        {
            hintText.text = "[ HINT ] 도망치는 마지막 조각을 잡아 슬롯에 끼워 넣으세요!";
        }
        UpdateUI();
    }

    // ★ [랜덤 목표 위치 설정]
    private void SetNewFleeTarget(int slotIndex)
    {
        if (slotTransforms == null || slotIndex < 0 || slotIndex >= slotTransforms.Length || slotTransforms[slotIndex] == null) return;

        Vector2 randomCircle = Random.insideUnitCircle * fleeRadius;
        fleeTargetPos = slotTransforms[slotIndex].position + new Vector3(randomCircle.x, randomCircle.y, 0f);
    }

    // ★ [T 버튼 실시간 도망 이동 업데이트]
    private void UpdateFleeingTButton()
    {
        if (!isTButtonMoving || isBeingDragged || pieceTransforms == null || pieceTransforms.Length == 0) return;

        int lastIndex = fleeingIndex;
        if (lastIndex < 0 || isPlaced[lastIndex] || pieceTransforms[lastIndex] == null) return;

        // 목표 방향으로 이동
        pieceTransforms[lastIndex].position = Vector3.MoveTowards(
            pieceTransforms[lastIndex].position,
            fleeTargetPos,
            fleeSpeed * Time.deltaTime
        );

        // 목표 위치 근처에 도달 시 다음 랜덤 위치 설정
        if (Vector3.Distance(pieceTransforms[lastIndex].position, fleeTargetPos) < 15f)
        {
            SetNewFleeTarget(fleeSlotIndex);
        }
    }

    private void CompleteButtonMerger()
    {
        isButtonCompleted = true;
        isTButtonMoving = false;

        int totalCount = pieceTransforms != null ? pieceTransforms.Length : 5;
        for (int i = 0; i < totalCount; i++)
        {
            if (pieceTransforms[i] != null) pieceTransforms[i].gameObject.SetActive(false);
            if (slotTransforms[i] != null) slotTransforms[i].gameObject.SetActive(false);
        }

        if (fullStartButton != null)
        {
            fullStartButton.gameObject.SetActive(true);
            fullStartButton.transform.SetAsLastSibling();
        }

        if (hintText != null)
        {
            hintText.text = "버튼이 완성되었습니다! 클릭하여 검사를 완료하세요.";
        }
    }

    private void OnFullStartButtonClicked()
    {
        if (!isGameActive) return;
        Success();
    }

    protected override void Update()
    {
        base.Update();
        if (!isGameActive) return;

        // 제한시간 카운트다운
        remainingTime -= Time.deltaTime;
        elapsedTime += Time.deltaTime;

        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            OnTimeOut();
            return;
        }

        UpdateTimerUI();

        // ★ 마지막 T 버튼 랜덤 이동 연출
        UpdateFleeingTButton();

        // 25초 지체 시 깜빡임 힌트
        if (elapsedTime >= 25f && !isButtonCompleted)
        {
            FlashNextPiece();
        }
    }

    private void OnTimeOut()
    {
        isGameActive = false;
        if (timerText != null) timerText.text = "TIME 00:00";
        if (hintText != null)
        {
            hintText.text = "시간 초과! 제시간에 버튼을 완성하지 못했습니다.";
        }
    }

    private void FlashNextPiece()
    {
        int totalCount = pieceTransforms != null ? pieceTransforms.Length : 5;
        for (int i = 0; i < totalCount; i++)
        {
            if (!isPlaced[i] && pieceTransforms[i] != null)
            {
                Graphic g = pieceTransforms[i].GetComponent<Graphic>();
                if (g != null)
                {
                    float alpha = Mathf.PingPong(Time.time * 4f, 0.6f) + 0.4f;
                    g.color = new Color(g.color.r, g.color.g, g.color.b, alpha);
                }
                break;
            }
        }
    }

    private void UpdateSilhouettes()
    {
        if (slotSilhouettes == null || slotSilhouettes.Length == 0) return;

        string[] characters = new string[] { "S", "T", "A", "R", "T" };

        for (int i = 0; i < slotSilhouettes.Length; i++)
        {
            if (slotSilhouettes[i] == null) continue;

            if (failCount >= 4)
            {
                if (i < characters.Length) slotSilhouettes[i].text = characters[i];
                slotSilhouettes[i].gameObject.SetActive(true);
            }
            else if (failCount >= 2)
            {
                if (i == 0)
                {
                    if (i < characters.Length) slotSilhouettes[i].text = characters[i];
                    slotSilhouettes[i].gameObject.SetActive(true);
                }
                else
                {
                    slotSilhouettes[i].gameObject.SetActive(false);
                }
            }
            else
            {
                slotSilhouettes[i].gameObject.SetActive(false);
            }
        }

        if (hintText != null && !isButtonCompleted && !hasEscapedOnce)
        {
            if (failCount >= 4) hintText.text = "[ HINT ] 모든 슬롯에 정답 실루엣이 표시됩니다.";
            else if (failCount >= 2) hintText.text = "[ HINT ] 첫 번째 슬롯에 'S' 실루엣이 나타납니다.";
            else hintText.text = "흩어진 버튼 조각을 드래그해 'START' 버튼을 완성하세요.";
        }
    }

    private int GetPlacedCount()
    {
        int count = 0;
        int totalCount = isPlaced != null ? isPlaced.Length : 0;
        for (int i = 0; i < totalCount; i++)
        {
            if (isPlaced[i]) count++;
        }
        return count;
    }

    private void UpdateUI()
    {
        if (failText != null) failText.text = $"실수 {failCount} 회";

        int count = GetPlacedCount();
        int totalCount = pieceTransforms != null ? pieceTransforms.Length : 5;
        if (piecesText != null) piecesText.text = $"PIECES {count} / {totalCount}";
    }

    private void UpdateTimerUI()
    {
        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(remainingTime / 60f);
            int seconds = Mathf.FloorToInt(remainingTime % 60f);
            timerText.text = string.Format("TIME {0:00}:{1:00}", minutes, seconds);
        }
    }

    protected override void GiveHint() { }
    protected override void RestartGame() { }
}