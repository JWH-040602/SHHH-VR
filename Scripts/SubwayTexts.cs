/// <summary>
/// 12/03: 화면에 나오는 문구 모음 (12/03 확정) — 문구를 바꿀 땐 여기만 고친 뒤 메뉴 51 실행
///  (씬에 저장된 값은 메뉴 51이 이 값으로 덮어씀)
/// </summary>
public static class SubwayTexts
{
    // 시작 화면
    public const string StartButton = "시작하기";
    public const string StartHint = "준비가 되면 '시작하기' 버튼을 눌러 주세요.";

    // 오프닝 (블랙아웃 위, 한 줄씩 차례로)
    public const string OpeningLine1 = "늘 사람들의 소음으로 가득한 출근길 지하철.";
    public const string OpeningLine2 = "평소에는 참고 넘겼지만";
    public const string OpeningLine3 = "오늘만큼은 참지 않기로 했다.";

    // 미션 카드가 사라진 뒤
    public const string StartPrompt = "이제 시작해 주세요.";   // 12/03 2차: 씬 2는 앉아서도 할 수 있어서 '일어나' 뺌

    // 미션 카드 본문
    public static readonly string[] Missions =
    {
        "맞은편 학생이 과자를 먹으며\n양옆 승객들에게 부스러기를 흘리고 있다.\n\n승객들 위에 떨어진 부스러기를 손으로 쓸어 모아\n온전한 과자 1개를 만든 뒤,\n학생의 과자 봉지에 다시 넣어 주자.",
        "잡상인이 큰 소리로 승객들에게 물건을 팔고 있다.\n잡상인의 카트가 임산부 앞을 가로막아\n임산부가 불편해하고 있다.\n\n카트를 힘껏 밀어 잡상인과 카트를\n임산부에게서 멀리 보내자.",
        "맞은편 아저씨가 이어폰 없이 큰 소리로 영상을 보고 있어\n양옆 승객들이 불편해하고 있다.\n\n아저씨의 휴대폰을 빼앗아 소리를 끄고 돌려주자.",
        "맞은편 아저씨가 코를 골며 다리를 쩍 벌리고 자고 있다.\n벌어진 다리와 이리저리 흔들리는 고개 때문에\n양옆 승객들이 불편해 보인다.\n\n흔들리는 고개를 바로 세우고,\n벌어진 무릎을 다소곳이 모아 주자.",
    };

    // 플레이 중 행동 안내
    public const string SnackCollect = "승객들 위의 과자 부스러기를\n손으로 쓸어 모아 주세요.";
    public const string SellerPush = "손을 휘둘러 미세요!";
    public const string PhoneGrab = "소리를 끄기 위해 휴대폰을 빼앗으세요.";   // 12/05: 폰 주변 노란 동그라미 위
    public const string PhoneScreen = "휴대폰을 터치해서 소리를 끄세요.";
    public const string PhoneReturn = "휴대폰을 아저씨에게 돌려주세요.";
    public const string SnoreHead = "손으로 머리를 받쳐 고개를 세워 주세요";   // 12/03 2차: 해야 할 행동을 직접 말해 줌
    public const string SnoreLegs = "다리를 모아 주세요";

    // 엔딩 (12/03) — 해결한 씬만, 목격자가 찍어 SNS에 올린 게시물처럼 (초안 — 확정 필요)
    public const string SnsApp = "출근스타그램";                 // 가상의 SNS 이름 (실제 서비스 이름·로고 대신)
    public const string SnsAccount = "line2_witness";   // 12/05: 아이디 형식
    public const string SnsMusicArtist = "블락비 바스타즈";   // 12/05: 계정 이름 밑 음악 (인스타 음악 스티커처럼)
    public const string SnsMusicTitle = "품행제로";
    public const string SnsTime = "방금";
    public const string SnsCaption = "오늘 출근길 지하철에서 본 사람 ㅋㅋㅋ 미친 거 아님?";
    public const string SnsTags = "#출근길 #지하철목격담 #2호선";
    public const int SnsLikesStart = 911;   // 12/05: 좋아요가 이 숫자에서
    public const int SnsLikes = 1218;       //        이 숫자까지 올라감
    public const int SnsCommentCount = 337; // 12/05: 댓글 수 (아이콘 줄 · "댓글 N개 모두 보기")
    public const int SnsReposts = 2848;    // 12/05: 아이콘 줄 숫자 (리포스트)
    public const int SnsShares = 337;    // 12/05: 아이콘 줄 숫자 (보내기)
    public const string SnsLikedBy = "hongdae_7am";   // 12/05: "○○님 외 여러 명이 좋아합니다"
    public static readonly string[,] SnsComments =
    {
        { "kim.daeri_92", "와 나도 저 칸이었으면 ㅋㅋㅋ" },
        { "quiet_commute07", "진심 속이 다 시원하네" },
        { "yeoksam_worker", "뭔 지하철 지 혼자 씀? 개념없는 짓하고 지는 영웅인줄 알겠지;;" },
    };
    public const string EndingNone = "오늘도 결국, 참고 말았다.";   // 하나도 해결 못 했을 때 (게시물 없음)
    public const string EndingThanks = "체험해 주셔서 감사합니다";
}
