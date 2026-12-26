# Daifugo Engine

トランプゲーム「大富豪（大貧民）」のルール処理と CPU 思考を行う C# ライブラリです。描画や UI には依存せず、
**カード・山札の管理、出し方の判定、出せる手の列挙、手番・パス・場流し・上がりの進行、順位と身分、ゲーム間のカード交換、CPU**
をまとめて提供します。

- UnityEngine などのエンジンや外部ライブラリに依存しない純粋な C# コード（Unity でもそのまま動作）
- 1 枚出し・同じ数字の複数枚出し・階段に対応し、ジョーカーはどのカードの代わりにもなる
- 2 ゲーム目以降の、身分によるカード交換に対応
- [特殊ルール](#特殊ルール)（8 切り・革命・縛り・11 バック・スペ 3 返し・都落ち・禁止上がり など）や
  [ローカルルール](#ローカルルール)（5 スキップ・7 渡し・9 戻し・9 もらい・K 牧師・9 リバース・10 捨て・Q ボンバー・数字縛り・差の数字縛り（2 数字縛りなど）・下剋上・砂嵐・救急車・天変地異・エンペラー・4 止め・10 返し・7 カウンター・10 封じ・6 バリア）をルールごとに切り替えられ、
  CPU もそのルールに合わせて手を選ぶ
- CPU には、他のプレイヤーの手札を含まない情報だけを渡す（イカサマをしない）
- 乱数を差し替えられるため、テストやリプレイで結果を固定できる
- NUnit によるテスト付き

様々なゲームで使い回せるよう、ゲームとして見せる部分以外（ルールの処理と CPU）は全てライブラリが持ちます。
ライブラリの外（ゲーム側）で行うのは、それをどう使うか・どう設定するか・どう表現するかです。

- 画面表示・入力・演出（カードの画像、出す・パスのボタン、待ち時間など）
- 表示する文章（ルール名・メッセージ・身分の名前など）
- どのルール・CPU の強さで遊ぶかを決めること（設定画面など。ライブラリの `DaifugoRuleSettings` / `DaifugoCpuLevel` で指定する）
- 何ゲーム続けるかなど、ゲーム全体の進行管理（セーブデータ、得点の集計など）

独自の考え方の CPU を使いたい場合は、`IDaifugoCpuStrategy` を実装して差し替えることもできます（[CPU を差し替える](#cpu-を差し替える)）。

> English summary is available at the [bottom of this page](#english-summary).

## 目次

- [動作環境](#動作環境)
- [導入方法](#導入方法)
- [クイックスタート](#クイックスタート)
- [全体像](#全体像)
- [カード](#カード)
- [出し方](#出し方)
- [ゲームの進行](#ゲームの進行)
- [カード交換](#カード交換)
- [CPU](#cpu)
- [よくある使い方](#よくある使い方)
- [ルール](#ルール)
- [ライブラリと利用側の役割](#ライブラリと利用側の役割)
- [制限事項](#制限事項)
- [テスト](#テスト)
- [ライセンス](#ライセンス)

## 動作環境

- C# 8.0 以降
- .NET Standard 2.1 相当の API（`HashCode` 等）
- Unity の場合は 2021.2 以降が目安です（開発・テストは Unity 6000.6 で実施）
- 外部ライブラリへの依存なし（テストのみ NUnit を使用）

## 導入方法

`*.cs` ファイルをそのまま自分のプロジェクトにコピーして使います（パッケージとしての配布は行っていません）。

1. このリポジトリを clone するか、ZIP でダウンロードします。
2. `Tests/` 以外の `*.cs` ファイルを、プロジェクトの任意の場所にコピーします。
3. 名前空間は `Zizo.Daifugo` です。`using Zizo.Daifugo;` して使ってください。

`AssemblyInfo.cs` はテストから内部クラスを参照するための設定です。テストを使わない場合も、残したままで問題ありません。

### Unity の場合

`Assets/` 以下の任意のフォルダにコピーすれば動作します。他のコードとアセンブリを分けたい場合は、
コピーしたフォルダに Assembly Definition を作成してください（UnityEngine を参照しないため、
`No Engine References` を有効にできます）。

### Unity 以外の .NET の場合

`netstandard2.1` / `net6.0` 以降などのプロジェクトに含めてください。C# 8.0 以降が必要です。

## クイックスタート

CPU 4 人で 1 ゲーム遊び、続けてカード交換をして 2 ゲーム目を遊ぶ例です（.NET のコンソールアプリでそのまま動きます。
この例はトップレベルステートメントを使うため、C# 9.0 以降が必要です）。

```csharp
using System;
using Zizo.Daifugo;

const int PlayerCount = 4;
var random = new DefaultRandomSource();
var cpu = new DaifugoCpuStrategy();

// 1. 1 ゲーム目を始める（シャッフルして配り、♦3 を持っているプレイヤーから始まる。既定の設定の場合）
DaifugoGame game = DaifugoGame.StartFirstGame(PlayerCount, random);
PlayGame(game);

// 2. 前のゲームの結果で 2 ゲーム目を始める
//    大富豪・富豪が渡すカードを選ぶと、大貧民・貧民の強いカードと交換され、大貧民から始まる
//    前のゲームと同じルールで続けるので、前のゲームの Settings を渡す
game = DaifugoGame.StartNextGame(game.GetResult(), game.Settings, random);
while (game.Phase == DaifugoPhase.Exchanging)
{
    DaifugoExchangeRequest request = game.PendingExchanges[0];
    game.GiveExchangeCards(request.Giver, cpu.ChooseExchangeCards(DaifugoPlayerView.Create(game, request.Giver), request.CardCount));
}
PlayGame(game);

void PlayGame(DaifugoGame game)
{
    // 3. 全員の順位が決まるまで、手番のプレイヤーが出すかパスする
    while (game.Phase == DaifugoPhase.Playing)
    {
        int player = game.CurrentPlayer;
        CardPlay play = cpu.ChoosePlay(DaifugoPlayerView.Create(game, player));
        DaifugoActionResult result = play == null ? game.Pass(player) : game.Play(player, play);

        Console.WriteLine(result.IsPass ? $"プレイヤー{player}: パス" : $"プレイヤー{player}: {result.Play}");
        if (result.IsFieldCleared)
        {
            Console.WriteLine("場が流れました");
        }
    }

    // 4. 結果を表示する
    DaifugoGameResult gameResult = game.GetResult();
    for (int position = 0; position < gameResult.FinishOrder.Count; position++)
    {
        int player = gameResult.FinishOrder[position];
        Console.WriteLine($"{position + 1}位: プレイヤー{player}（{gameResult.Titles[player]}）");
    }
}
```

## 全体像

| 型 | 役割 |
| --- | --- |
| `Card` / `CardSuit` / `CardRank` | 1 枚のカード（スートと数字、ジョーカー） |
| `CardNotation` | カードを文字で表す・文字から読む（`"S3 H3 JK"` など） |
| `Deck` | 山札の作成とシャッフル |
| `IRandomSource` / `DefaultRandomSource` | シャッフルなどに使う乱数源 |
| `PlayType` / `CardPlay` | 出し方の形（Group / Stairs / Emperor）と、場に出す 1 回分のカード |
| `PlayAnalyzer` | 選んだカードが、どの出し方になるかを判定する |
| `DaifugoRules` | 場に出せるかの判定と、出せる手の列挙 |
| `DaifugoPlayContext` | 場に出せるかを判定する時に渡す、場の状況（場の手・強さの向き・縛り）とルール設定 |
| `DaifugoGame` | 1 ゲーム（配ってから全員の順位が決まるまで）の進行 |
| `DaifugoPhase` | ゲームの段階（カード交換中・カードを出している・終了） |
| `DaifugoActionResult` / `DaifugoActionEvent` | 出した・パスした結果と、その時に起きたこと（場が流れた、上がった、8 切り、革命 など） |
| `DaifugoGameResult` | 1 ゲームの結果（上がった順と身分）。次のゲームのカード交換に使う |
| `DaifugoTitle` / `DaifugoTitles` | 身分と、順位から身分を決める処理 |
| `DaifugoExchangeRequest` / `DaifugoExchangeRecord` | カード交換で、まだ渡していない分と、渡したカード |
| `IDaifugoCpuStrategy` / `DaifugoCpuStrategy` | CPU の考え方と、同梱の CPU |
| `DaifugoMoveEvaluation` / `DaifugoMoveReason` | CPU が手につけたスコアと、その理由 |
| `DaifugoCpuLevel` | CPU の強さ（弱い・普通・強い） |
| `DaifugoPlayerView` | CPU に見せてよい情報（自分の手札と公開情報） |

それぞれ型名と同じ名前のファイルに入っています。

ゲームの進行（`DaifugoGame`）はルール（`DaifugoRules`）を使い、CPU のことは知りません。
CPU は `DaifugoPlayerView` だけを見て手を選ぶため、ゲームの進行とは独立して差し替えられます。

## カード

`Card` はスート（`CardSuit`）と数字（`CardRank`）を持つ値型です。スートと数字が同じなら同じカードとみなすため、
`==` での比較や `Contains()`・`Remove()` にそのまま使えます（ジョーカー同士も同じカードです）。

| メンバー | 内容 |
| --- | --- |
| `new Card(suit, rank)` | カードを作る（ジョーカーは `Card.Joker`） |
| `Suit` / `Rank` | スートと数字（ジョーカーは `CardSuit.Joker` / `CardRank.None`） |
| `IsJoker` | ジョーカーか |
| `Strength` | カード単体の強さ（3 が最弱、2 が最強、ジョーカーは `Card.JokerStrength` でさらに強い） |
| `Card.CompareByStrength` | 弱い順に並べるための比較（強さが同じなら ♠ ♥ ♦ ♣ の順） |
| `Card.NumberRanks` | 数字のカードの数字の一覧（3〜2 の 13 種類、弱い順）。数字を全て調べる時などに使う |
| `Card.IsNumberRank(rank)` | 3〜2 の数字か（`CardRank.None` は false） |
| `Parse(text)` / `ToString()` | 文字から作る・文字で表す（下記） |

`CardRank` の値は強さの順になっています（`Three` = 3 〜 `King` = 13、`Ace` = 14、`Two` = 15）。

### 文字での表し方

テストやデバッグ、ログの出力に使えます。`ToString()` で書き出した文字は、`Parse()` でそのまま読み戻せます。

| 文字 | 意味 |
| --- | --- |
| `S` / `H` / `D` / `C` | スート（♠ スペード / ♥ ハート / ♦ ダイヤ / ♣ クラブ） |
| `3`〜`9`, `10`（`T` でも可）, `J`, `Q`, `K`, `A`, `2` | 数字 |
| `JK` | ジョーカー |

```csharp
Card card = Card.Parse("H10");                          // ♥10
List<Card> cards = CardNotation.ParseCards("S3 H3 JK"); // 空白区切りで複数
string text = CardNotation.Format(cards);               // "S3 H3 JK"
```

読めない文字の場合は `FormatException` を投げます。

### 山札

```csharp
List<Card> deck = Deck.Create();           // 52 枚＋ジョーカー 2 枚（Deck.Create(jokerCount) で枚数を変えられる）
Deck.Shuffle(deck, new DefaultRandomSource());
```

`DaifugoGame` を使う場合、配る処理はライブラリが行うため、山札を直接扱う必要はありません。
山札の中身を変える場合は、`DaifugoRuleSettings` に渡します（[山札・配る枚数を変える](#山札配る枚数を変える)）。

## 出し方

場に出す 1 回分のカードを `CardPlay` で表します。

| 形（`PlayType`） | 内容 |
| --- | --- |
| `Group` | 同じ数字のカード（1 枚出し、2 枚出し…）。ジョーカーは同じ数字の代わりになる |
| `Stairs` | 階段（同じスートで、数字が連続する 3 枚以上）。ジョーカーは抜けている数字の代わりになる |
| `Emperor` | エンペラー（スートが全て違う、数字が連続する 4 枚）。ジョーカーは抜けている数字・スートの代わりになる。[エンペラー](#ローカルルール)が有効な時だけ出せる |

`CardPlay`

| メンバー | 内容 |
| --- | --- |
| `Type` | 形 |
| `Cards` / `Count` | 出すカード（弱い順）と枚数 |
| `Strength` | 強さ。Group はそろえた数字（ジョーカーだけなら `Card.JokerStrength`）、Stairs / Emperor は一番弱い数字 |
| `LowestRank` / `HighestRank` | 一番弱い数字・一番強い数字（ジョーカーで補った数字を含む） |
| `JokerRanks` | ジョーカーが代わりになっている数字（弱い順。Group はそろえた数字をジョーカーの枚数だけ、Stairs / Emperor は抜けている数字） |
| `StairsSuit` | 階段のスート（Group / Emperor は `CardSuit.Joker`） |
| `ContainsJoker` / `IsJokerOnly` | ジョーカーを含むか・ジョーカーだけか |
| `HasSameCards(other)` | 同じカードの組み合わせか |

### 出し方を判定する（PlayAnalyzer）

```csharp
IReadOnlyList<CardPlay> plays = PlayAnalyzer.Analyze(CardNotation.ParseCards("D5 D6 JK"));
// plays[0]: Stairs、5-6-7（ジョーカーは 7 の代わり）
// plays[1]: Stairs、4-5-6（ジョーカーは 4 の代わり）
```

- 出せない組み合わせなら、空のリストを返します
- 階段の端にジョーカーを使った場合は、上側・下側のどちらにも補えるので、補い方ごとに別の解釈として強い順に返します
  （例: `D5 D6 JK` は 5-6-7 と 4-5-6。3 より下・2 より上には伸ばせないので、`DA D2 JK` は K-A-2 だけ）
- `DaifugoRules.FindPlay()`（`DaifugoGame.FindPlay()`）は、場に出せる解釈のうち、今の強さの向きで一番強いものを選びます
  （普段は上側、革命中・11 バック中など強さが逆の時は下側）。`GetLegalPlays()` は補い方の違う手を全て返します
- プレイヤーに補い方を選ばせたい場合は、`DaifugoRules.FindPlays()`（`DaifugoGame.FindPlays()`）で場に出せる解釈を全て得て、
  選んだものを `Play(player, play)` に渡します（並び順は Group・Stairs・Emperor の順で、同じ形の中では今の強さの向きで強い順。先頭は `FindPlay()` と同じ）
- ジョーカーが複数枚の場合は、Group と Stairs の両方として解釈できることがあり、その場合は両方を返します
- エンペラーの形は、ルールで有効かどうかに関係なく返します（出せるかは `DaifugoRules` がルール設定を見て判定します）

### 出せるかを判定する（DaifugoRules）

場の状況は `DaifugoPlayContext` にまとめて渡します。ゲーム中の状況は `DaifugoGame.PlayContext` / `DaifugoPlayerView.PlayContext` で得られます。
自分で作る場合は、ルール設定と、場の手（空なら null）・強さが逆か・縛られたスートを指定します（省略すると、場が空・強さは普段どおり・縛りなし）。

```csharp
var context = new DaifugoPlayContext(
    settings,
    fieldPlay: fieldPlay,
    isStrengthReversed: false,
    lockedSuits: new[] { CardSuit.Spade }
);
IReadOnlyList<CardPlay> plays = DaifugoRules.GetLegalPlays(hand, context);
```

| メソッド | 内容 |
| --- | --- |
| `CanBeat(play, context)` | 場に出せるか。同じ形・同じ枚数で、より強い場合だけ出せる（場が空なら、階段が無効な時の階段以外は出せる） |
| `FindPlay(cards, context)` | 選んだカードを場に出せる場合は、その出し方を返す（出せない場合は null） |
| `FindPlays(cards, context)` | 選んだカードを場に出せる出し方を全て返す（ジョーカーの補い方ごと。出せない場合は空） |
| `GetLegalPlays(hand, context)` | 手札から出せる手を全て返す（弱い順。同じ強さなら枚数の少ない順） |
| `GetStrongestCards(hand, count)` | 手札から強い順に count 枚を返す |
| `ContainsAll(hand, cards)` | cards が手札に含まれているか（枚数も見る） |
| `CausesEightCut(play, settings)` | 8 切りになる手か（8 切りが有効な時だけ true。数字は `settings.EightCutRanks`） |
| `IsRevolutionPlay(play)` / `CausesRevolution(play, settings)` | 革命になる手か（同上。`CausesRevolution()` は階段革命が有効なら `IsStairsRevolutionPlay()` も見る） |
| `IsStairsRevolutionPlay(play)` | 階段革命になる手か（4 枚以上の階段。ルール設定は見ない） |
| `CausesSixReturn(play, settings)` | 6 戻しになる手か（11 バック中かどうかは見ない。数字は `settings.SixReturnRanks`） |
| `CausesTenSeal(play, settings)` | 10 封じになる手か（10 封じ中かどうかは見ない。数字は `settings.TenSealRanks`） |
| `CausesSixBarrier(play, settings)` | 6 バリアになる手か（6 バリア中かどうかは見ない。数字は `settings.SixBarrierRanks`） |
| `IsTenSealedCard(card, context)` | 10 封じで出せなくなるカードか（ジョーカーと、今の強さの向きで一番強い数字。10 封じ中かどうかは見ない） |
| `CausesSandstorm(play, settings)` | 砂嵐になる手か（砂嵐が有効な時だけ true。数字は `settings.SandstormRanks`） |
| `CausesAmbulance(play, settings)` | 救急車になる手か（救急車が有効な時だけ true。数字は `settings.AmbulanceRanks`） |
| `CausesFieldClear(play, fieldPlay, settings)` | 出すとその場で場が流れる手か（8 切り・スペ 3 返し・砂嵐・救急車） |
| `CausesCataclysm(hand, settings)` | 天変地異になる手札か（天変地異が有効な時だけ true。数字は `settings.CataclysmRanks`） |
| `CausesElevenBack(play, settings)` | 11 バックになる手か（数字は `settings.ElevenBackRanks`） |
| `CausesSpadeThreeReturn(play, fieldPlay, settings)` | スペ 3 返しになる手か（スペ 3 返しが有効な時だけ true。カードは `settings.SpadeThreeReturnCards`） |
| `IsForbiddenFinishCard(card, isReversed, settings)` | 禁止上がりのカードか（禁止上がりが有効かどうかは見ない） |
| `GetRankCount(play, rank)` / `GetRankCount(play, ranks)` | 手の中で、その数字（どれかの数字）として出したカードの枚数（複数枚出しはその枚数、階段は数字ごとに 1 枚。ジョーカーで補った分も含む） |

出す前に「この手を出すと革命になる」などを表示したい時は、`Causes〇〇()` を使います。

`DaifugoGame` を使う場合は、同じ名前のメソッド（`FindPlay()` / `FindPlays()` / `GetLegalPlays()`）がゲームの状態（手番・手札・場）を見て判定します。

## ゲームの進行

`DaifugoGame` は 1 ゲーム（配ってから全員の順位が決まるまで）を管理します。
プレイヤー番号は `0` 〜 `PlayerCount - 1` で、手番は番号の順（最後の次は 0）に回ります。上がったプレイヤーは飛ばします。

### 始める

| メソッド | 内容 |
| --- | --- |
| `StartFirstGame(settings, random)` | 1 ゲーム目。シャッフルして全員に配り、`settings.FirstGameStart` で決めたプレイヤー（既定は♦3 を持っているプレイヤー）から始める |
| `StartNextGame(previousResult, settings, random)` | 2 ゲーム目以降。配った後、前のゲームの身分でカード交換をする（[カード交換](#カード交換)）。`settings` の人数は前のゲームと同じにする |
| `StartFirstGame(playerCount, random)` | ルール設定を省略した版（人数以外は `DaifugoRuleSettings.Default` と同じ）。2 ゲーム目以降は `game.Settings` を `StartNextGame()` に渡す |
| `FromHands(hands, startPlayer)` | 配る手札を指定して始める（テスト・デバッグ・チュートリアル用。カード交換はしない） |

山札の枚数が人数で割り切れない時は、余る枚数のカードを配る前にランダムに抜き、全員の手札を同じ枚数にします（`IsEvenDealEnabled`。既定はあり）。
ジョーカーは抜きません。抜いたカードはそのゲームでは使わず、誰にも見えません（CPU も知らないまま推測します）。例えば既定の 54 枚を 4 人に配る場合は、2 枚抜いて 13 枚ずつになります。
`With(isEvenDealEnabled: false)` にすると山札を全て配り、割り切れない分は、ランダムに決まる配り始めに近いプレイヤーが 1 枚多く持ちます。
手札は常に弱い順に並んでいます。

### ルール設定

`DaifugoRuleSettings` で人数・山札・特殊ルールの有無を指定します。作った後は変更できません。
`Default`（または `Basic`）から、`With()` で一部だけ変えた設定を作ります。
ルールが増えると `With()` の引数も増えるため、引数は順番ではなく名前で指定してください。

```csharp
var settings = DaifugoRuleSettings.Default.With(
    playerCount: 5,
    deck: Deck.Create(jokerCount: 1),
    isElevenBackEnabled: false,
    isForbiddenFinishEnabled: false
);
DaifugoGame game = DaifugoGame.StartFirstGame(settings, random);
// ...
game = DaifugoGame.StartNextGame(game.GetResult(), settings, random);
```

| メンバー | 内容 |
| --- | --- |
| `PlayerCount` | 人数（2 人以上、山札の枚数以下） |
| `DeckCards` | 山札（既定は `Deck.Create()` = 52 枚＋ジョーカー 2 枚）。同じカードが何枚あってもよい |
| `PossibleCards` | あり得るカード（プレイヤーから見て山札に入っている可能性のあるカード。既定は `DeckCards` と同じ） |
| `HandCardCount` | 1 人に配る枚数（既定は `DealAllCards`（0）= 山札を全て配る） |
| `IsEvenDealEnabled` | 山札を全て配る時、人数で割って余る枚数のカードを配る前に抜いて、手札の枚数を揃えるか（既定はあり。ジョーカーは抜かない） |
| `EvenDealRemovedCardCount` | `IsEvenDealEnabled` で、配る前に抜く枚数（抜かない場合は 0） |
| `FixedDealCards` | プレイヤーごとの、必ず配るカード（既定はなし。手札の枚数は変わらず、残りはランダムに配る。山札に含まれている必要がある） |
| `RequiredDeckCardCount` | 配るのに必要な山札の枚数（全て配る場合は人数分、`HandCardCount` を決めた場合は人数 × その枚数）。山札はこれ以上の枚数にする |
| `StrongestRank` / `WeakestRank` | あり得るカードの中で一番強い数字・一番弱い数字（禁止上がりの「一番強い数字」に使う） |
| `IsStairsEnabled` | 階段を出せるか（既定はあり） |
| `IsEightCutEnabled` | 8 切りの有無（既定はあり） |
| `IsRevolutionEnabled` | 革命の有無（既定はあり） |
| `IsSuitLockEnabled` | 縛りの有無（既定はあり） |
| `IsElevenBackEnabled` | 11 バックの有無（既定はあり） |
| `IsSpadeThreeReturnEnabled` | スペ 3 返しの有無（既定はあり） |
| `IsDaifugoFallEnabled` | 都落ちの有無（既定はあり） |
| `IsForbiddenFinishEnabled` | 禁止上がりの有無（既定はあり） |
| `IsPartialSuitLockEnabled` | 片縛りの有無（既定はなし。縛りの動きも含むので、これだけでも使える） |
| `IsColorLockEnabled` | 色縛り（同じ色の組み合わせの手が続くと、その色しか出せない）の有無（既定はなし） |
| `IsPassLockoutEnabled` | パスしたら、場が流れるまで出せないか（既定はあり） |
| `IsForcedPlayEnabled` | パス禁止（出せる手がある時は必ず出す）の有無（既定はなし） |
| `FieldCount` | カードを出す場の数（既定は 1。「場を複数にする」を参照） |
| `IsHandRotationEnabled` | 手札の回し渡し（場が流れるたびに、全員がランダムな 1 枚を次のプレイヤーに渡す）の有無（既定はなし） |
| `IsParityFieldEnabled` | 偶奇場（奇数だけの場と偶数だけの場が、場が流れるたびに入れ替わる）の有無（既定はなし） |
| `IsDaifugoLeewayEnabled` | 大富豪の余裕（前のゲームの大富豪は、最初の手番で必ずパスする）の有無（既定はなし） |
| `IsCardCountRankingEnabled` | 残り枚数で順位（誰かが上がったらゲームが終わり、残りは手札の枚数で順位を付ける）の有無（既定はなし） |
| `RandomRevolutionStepPercent` | 勝手に革命（出したカードに関係なく、ランダムに革命が起きる）の、手番ごとの確率の上げ幅（%。0〜100。既定は 0 で、起きない） |
| `IsFiveSkipEnabled` / `IsSevenPassEnabled` / `IsNineReturnEnabled` / `IsNineDemandEnabled` / `IsPassAroundEnabled` / `IsNineReverseEnabled` / `IsTenDiscardEnabled` / `IsQueenBomberEnabled` | 5 スキップ・7 渡し・9 戻し・9 もらい・K 牧師・9 リバース・10 捨て・Q ボンバーの有無（既定はなし） |
| `IsNumberLockEnabled` | 数字縛りの有無（既定はなし） |
| `IsStepNumberLockEnabled` | 差の数字縛り（2 数字縛りなど）の有無（既定はなし） |
| `StepNumberLockSteps` | 差の数字縛りになる差（1〜12。複数指定できる。既定は 2 だけ） |
| `IsGekokujoEnabled` | 下剋上の有無（既定はなし） |
| `IsStairsRevolutionEnabled` | 階段革命の有無（既定はなし。革命が無効でも使える。階段が無効なら起きない） |
| `IsUprisingEnabled` | 一揆（前のゲームの大貧民は、同じ数字の 3 枚以上で革命を起こせる）の有無（既定はなし。革命が無効でも使える） |
| `IsSixReturnEnabled` | 6 戻しの有無（既定はなし） |
| `IsSandstormEnabled` / `IsAmbulanceEnabled` / `IsCataclysmEnabled` / `IsEmperorEnabled` | 砂嵐・救急車・天変地異・エンペラーの有無（既定はなし） |
| `IsFourStopEnabled` / `IsTenReturnEnabled` / `IsSevenCounterEnabled` | 4 止め・10 返し・7 カウンターの有無（既定はなし。8 切りが有効な時だけ使う） |
| `IsTenSealEnabled` | 10 封じの有無（既定はなし） |
| `IsSixBarrierEnabled` | 6 バリアの有無（既定はなし） |
| `IsLuckySevenEnabled` / `IsAssassinationEnabled` / `IsQueenUnlockEnabled` | ラッキーセブン・暗殺・Q 解きの有無（既定はなし） |
| `IsJokerClaimEnabled` / `IsAceRotationEnabled` / `IsKingPickupEnabled` / `IsFourBlastEnabled` | ジョーカー請求・A 回し・K 拾い・4 爆破の有無（既定はなし） |
| `DaifugoExchangeCardCount` / `FugoExchangeCardCount` | カード交換で渡す枚数（既定は 2 枚・1 枚。0 なら交換しない。手札より多い場合は、手札の枚数だけ渡し合う） |
| `IsExchangeReceiveFirstEnabled` | カード交換で、大富豪・富豪が先にカードを受け取ってから、渡すカードを選ぶか（既定はなし = 元の手札から選んだ後に、同時に交換する） |
| `IsReverseExchangeEnabled` | 逆のカード交換（大富豪・富豪が一番強いカードを渡し、大貧民・貧民が渡すカードを選ぶ）の有無（既定はなし） |
| `UnexchangeableCards` | カード交換で渡せないカード（既定はなし。強いカードを自動で渡す側は、これを飛ばして渡す） |
| `FirstGameStart` | 1 ゲーム目の最初の手番（`DaifugoFirstGameStart`: `StartCardHolder` = `StartCard` を持っているプレイヤー（既定）、`Random` = ランダム） |
| `StartCard` | 最初の手番を決めるカード（既定は♦3。どのカードでもよい。例: `With(startCard: Card.Parse("C3"))` で♣3） |
| `NextGameStart` | 2 ゲーム目以降の最初の手番（`DaifugoNextGameStart`: `Daihinmin` = 大貧民（既定）、`Daifugo` = 大富豪、`SameAsFirstGame` = 1 ゲーム目と同じ決め方。カードで決める場合は、カード交換の後に持っているプレイヤー、`Random` = ランダム） |
| `Default` | 既定の設定（4 人、ジョーカー 2 枚、手札の枚数を揃えて配る、階段・特殊ルールあり（片縛り・階段革命・6 戻しと、ローカルルールはなし）、パスしたら場が流れるまで出せない、1 ゲーム目は♦3・2 ゲーム目以降は大貧民から） |
| `Basic` | 基本ルールだけの設定（4 人、ジョーカー 2 枚、手札の枚数を揃えて配る、階段あり、特殊ルール全てなし、パスしても次の手番で出せる。最初の手番は `Default` と同じ）。`Basic.With(...)` で一部だけ有効にできる |

始めたゲームの設定は `DaifugoGame.Settings` で読めます。
`Equals()` は全ての項目が同じ時に true を返します（保存しておいた設定と比べる時などに使えます）。
設定の保存・読み込みの形式はライブラリでは決めていないので、必要な項目を読んで保存し、読み込む時は `With()` で作り直してください。

### 山札・配る枚数を変える

山札は、利用する側で `Card` のリストとして自由に作り、`With(deck: ...)` で渡します（指定しなければ、通常の 52 枚＋ジョーカー 2 枚です）。
山札を作る時は、`Deck.Create()` に `DeckExtensions` の関数（どれも新しいリストを返します）や LINQ を組み合わせます。

| 関数 | 内容 |
| --- | --- |
| `Repeat(count)` | 山札を count 組分つなげる |
| `AddCards(cards)` / `AddCards(card, count)` | カードを足す |
| `RemoveCards(cards)` / `RemoveCards(card, count)` | カードを、指定した枚数だけ除く（LINQ の `Except` と違い、残りの同じカードは残る。足りなければ例外） |
| `RemoveRandom(count, random)` | ランダムに count 枚を除く |

数字やスートで絞り込む場合は、LINQ の `Where` を使います。
1 人に配る枚数は `With(handCardCount: ...)` で決めます。配らなかったカードはそのゲームでは使わず、誰にも見えません。

```csharp
DaifugoRuleSettings settings = DaifugoRuleSettings.Default;

// 2 デックを混ぜる
DaifugoRuleSettings twoDecks = settings.With(deck: Deck.Create().Repeat(2));

// ジョーカーが 10 枚
DaifugoRuleSettings manyJokers = settings.With(deck: Deck.Create(jokerCount: 10));

// A〜5 だけ（強さは 3 < 4 < 5 < A < 2。A は 14、2 は 15 なので、範囲ではなく数字を並べて指定する）
CardRank[] keptRanks = { CardRank.Ace, CardRank.Two, CardRank.Three, CardRank.Four, CardRank.Five };
DaifugoRuleSettings aceToFive = settings.With(
    deck: Deck.Create().Where(card => card.IsJoker || keptRanks.Contains(card.Rank)));

// ♠3 を 1 枚だけ除く（2 デックでも、残りの♠3 は残る）
DaifugoRuleSettings noSpadeThree = settings.With(deck: Deck.Create().Repeat(2).RemoveCards(Card.Parse("S3"), 1));

// 手札 3 枚の短期決戦
DaifugoRuleSettings shortGame = settings.With(handCardCount: 3);

// 山札から伏せて 10 枚抜く（抜く前のカードを possibleCards に渡すと、CPU は抜いたカードを知らないまま推測する）
List<Card> fullDeck = Deck.Create();
DaifugoRuleSettings removedTen = settings.With(
    deck: fullDeck.RemoveRandom(10, random),
    possibleCards: fullDeck);
```

- `possibleCards` は、プレイヤーから見て山札に入っている可能性のあるカードです。省略すると山札と同じになります。山札を全て含んでいる必要があります
- `deck` を指定して `possibleCards` を省略すると、あり得るカードは新しい山札と同じになります
- `DaifugoPlayerView.Settings` では、`DeckCards` も `PossibleCards` と同じになります（伏せて抜いたカードは CPU にも見えません）
  また、`FixedDealCards` は空になります（他のプレイヤーに必ず配ったカードは見えません）
- 階段・エンペラーは、本来の数字の並びで続いている必要があります（A〜5 の山札では 5 と A は続きません）。ジョーカーは山札にない数字の代わりにもなります
- 1 ゲーム目の最初の手番を決めるカード（♦3 など）を誰も持っていない場合（配る前に抜かれた場合も含む）は、一番弱いカード（強さが同じならスートの順）を持っているプレイヤーから始めます。複数のプレイヤーが持っている場合は、その中からランダムに決めます
- 抜く枚数を人数で割り切れるように決めなくても、`IsEvenDealEnabled` が有効なら、残りの余りも配る前に抜かれます。`handCardCount` を決めた場合は元々同じ枚数になるので、何もしません
- ジョーカー以外のカードが余りの枚数より少ない山札では、揃えられないため抜かずに配ります
- 山札の枚数は `RequiredDeckCardCount` 以上にする必要があります。伏せて抜ける枚数は `DeckCards.Count - RequiredDeckCardCount` までです
- Q ボンバーで指定する数字の数は、数字の種類の数（`Card.NumberRanks.Count` = 13）までです
- 配った時の手札は `MaxInitialHandCardCount`（56 枚）までです（CPU が手札の分け方を探せる枚数に合わせた上限）。カード交換・7 渡し・9 戻しで受け取って 64 枚を超えた場合も CPU は動きますが、その間は手札の見積もりが簡易になります（同じ数字ごとにまとめるだけ）

### 特殊カードの数字を変える

8 切り・11 バックなど、特定の数字で起きる効果は、起きる数字を `With()` で変えられます（指定しなければ通常の数字です）。
ルールの有無（`isEightCutEnabled` など）とは別の項目なので、有効にするのも忘れないでください。

| 項目 | 内容（既定の数字） |
| --- | --- |
| `EightCutRanks` | 8 切り（8）。禁止上がりの「8 切りのカード」もこの数字になる |
| `ElevenBackRanks` | 11 バック（J） |
| `SixReturnRanks` | 6 戻し（6） |
| `FiveSkipRanks` | 5 スキップ（5） |
| `SevenPassRanks` | 7 渡し（7） |
| `NineReturnRanks` | 9 戻し（9） |
| `NineDemandRanks` | 9 もらい（9） |
| `PassAroundRanks` | K 牧師（K） |
| `NineReverseRanks` | 9 リバース（9） |
| `TenDiscardRanks` | 10 捨て（10） |
| `QueenBomberRanks` | Q ボンバー（Q） |
| `SandstormRanks` | 砂嵐（3）。この数字の 3 枚出しで起きる |
| `AmbulanceRanks` | 救急車（9）。この数字の 2 枚出しで起きる |
| `CataclysmRanks` | 天変地異（3〜10）。配った時の大貧民の手札が、この数字だけ（ジョーカーなし）なら起きる |
| `FourStopRanks` | 4 止め（4）。この数字を、出た 8 の枚数の 2 倍そろえて出す |
| `TenReturnRanks` | 10 返し（10）。この数字を、出た 8 と同じスート・同じ枚数そろえて出す |
| `TenSealRanks` | 10 封じ（10） |
| `SixBarrierRanks` | 6 バリア（6） |
| `LuckySevenRanks` | ラッキーセブン（7）。この数字のちょうど 3 枚出しで起きる |
| `QueenUnlockRanks` | Q 解き（Q） |
| `JokerClaimRanks` | ジョーカー請求（4）。この数字の枚数だけジョーカーを請求する |
| `AceRotationRanks` | A 回し（A）。この数字の枚数だけ渡す |
| `KingPickupRanks` | K 拾い（K）。この数字の枚数だけ取る。この数字のカードは捨て札から取らない |
| `FourBlastRanks` | 4 爆破（4）。この数字の枚数だけ捨てる |

スペ 3 返しで返せるカード（`SpadeThreeReturnCards`、既定は♠3）、7 カウンターで出せるカード（`SevenCounterCards`、既定は♦7）と、
最初の手番を決めるカード（`StartCard`、既定は♦3）も、同じように変えられます。

```csharp
// 8 切りの代わりに 4 切り
DaifugoRuleSettings fourCut = DaifugoRuleSettings.Default.With(eightCutRanks: new[] { CardRank.Four });

// 4・7・J のどれでも 11 バック
DaifugoRuleSettings manyBacks = DaifugoRuleSettings.Default.With(
    elevenBackRanks: new[] { CardRank.Four, CardRank.Seven, CardRank.Jack });

// ♥5 でジョーカーを返す（♠3 では返せない）
DaifugoRuleSettings heartFiveReturn = DaifugoRuleSettings.Default.With(
    spadeThreeReturnCards: CardNotation.ParseCards("H5"));

// 天変地異は 3〜8 だけの手札で起きる
DaifugoRuleSettings strictCataclysm = DaifugoRuleSettings.Default.With(
    isCataclysmEnabled: true,
    cataclysmRanks: Card.NumberRanks.Where(rank => rank <= CardRank.Eight));
```

- 複数の数字を指定すると、どれかを含む手で起きます。枚数で決まる効果（5 スキップで飛ばす人数、7 渡しで渡す枚数など）は、指定した数字のカードの枚数の合計です
- 1 つの数字を複数の効果に指定すると、全て起きます（例: 7 を 7 渡しと 10 捨ての両方に指定すると、渡してから捨てる）。組み合わせが不自然にならないかは、利用側で判断してください
- 11 バック中に 11 バックの数字を出しても、11 バックのままです
- 空のリストを指定すると、その効果は起きません。指定できるのは 3〜2 の数字だけです（スペ 3 返しのカードには、ジョーカーは指定できません）

### 場を複数にする

`FieldCount` を 2 以上にすると、手番のプレイヤーは好きな場を 1 つ選んで出します。

```csharp
DaifugoRuleSettings settings = DaifugoRuleSettings.Default.With(fieldCount: 2);
DaifugoGame game = DaifugoGame.StartFirstGame(settings, new DefaultRandomSource());
var cpu = new DaifugoCpuStrategy();

int player = game.CurrentPlayer;
DaifugoMoveEvaluation move = cpu.ChooseMove(DaifugoPlayerView.CreateForAllFields(game, player));
DaifugoActionResult result = move.IsPass
    ? game.Pass(player)
    : game.Play(player, move.Play, move.Field);

CardPlay secondFieldPlay = game.Fields[1].Play; // 2 つ目の場に出ているカード（空なら null）
```

- 場に出したカードが、出したプレイヤーの次の手番まで残っていたら、その場が流れます（1 周の間、誰も重ねなかった場合）。流れた場は `DaifugoActionResult.ClearedFields` で読めます
- 縛り・11 バックや、8 切りなどで場が流れることは、場ごとに独立します。革命は全ての場に効きます
- 8 切りなどで続けて出す時、もう一方の場に残っている自分のカードには重ねられません
- パスしても、次の手番でまた出せます（`IsPassLockoutEnabled` は使いません）。パスできないのは、全ての場が空の時だけです
- `GetLegalPlays` / `FindPlay` / `FindPlays` / `Play` / `IsForbiddenFinish` は、最後の引数 `field` で場を指定します（省略すると最初の場）。
  `FieldPlay` や `PlayContext` などは最初の場の状態なので、`Fields` と `GetPlayContext(field)` を使ってください
- 9 リバースとは一緒に使えません（`With()` で例外になります）
- 同梱の CPU は、場ごとに別々に考えて、一番良い手を選びます（場をまたぐ読みはしません）

### 状態を読む

| メンバー | 内容 |
| --- | --- |
| `Phase` | 段階（`Exchanging` = カード交換中、`Playing` = カードを出している、`Finished` = 終了） |
| `CurrentPlayer` | 手番のプレイヤー（`Playing` 以外は `DaifugoGame.NoPlayer`） |
| `FieldPlay` / `FieldPlayer` | 場に出ているカードと、最後に出したプレイヤー（場が空なら null / `NoPlayer`） |
| `GetHand(player)` | 手札（弱い順） |
| `IsFinished(player)` / `ActivePlayerCount` | 上がったか・まだ上がっていないプレイヤーの数 |
| `FinishOrder` | 上がった順のプレイヤー番号（先頭が 1 位） |
| `PlayedCards` | このゲームで場に出たカード（出た順。10 捨て・Q ボンバー・4 爆破・ラッキーセブンで捨てたカードも含み、K 拾いで取られたカードは除く） |
| `PassedPlayers` | 場が流れてからパスしたプレイヤー（パスした順。パスの後に出したプレイヤーは除く。5 スキップで飛ばされたプレイヤーも含む）。場が流れると空になる |
| `LockedSuits` / `LockedColors` | 縛られているスート・色縛りで縛られている色の組み合わせ（縛られていなければ空） |
| `LockedRank` / `IsNumberLocked` | 数字縛り・差の数字縛りで、場の手が表す数字（縛られていなければ null） |
| `LockedRankStep` | 次に出せる数字との差（数字縛りは 1、差の数字縛りは `StepNumberLockSteps` のうち縛りになった時の差。縛られていなければ 0） |
| `IsTenSealed` | 10 封じ中か（場が流れるまで、一番強い数字とジョーカーを含む手を出せない） |
| `IsSixBarrier` | 6 バリア中か（場が流れるまで、出した手の特殊カードの効果が起きない） |
| `IsTurnOrderReversed` | 9 リバースで、手番の回る向きが逆か（番号の大きい順に回る） |
| `PendingChoice` | 7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらいで出したプレイヤーが、K 牧師で全員が 1 人ずつ、4 止め・10 返し・7 カウンターで返せるプレイヤーが、4 爆破で場を取ったプレイヤーが、選ぶのを待っていること（なければ null） |
| `IsPassRequired(player)` | 大富豪の余裕で、player がまだ最初の手番を終えていないか（true なら、手番が来てもパスするしかない） |
| `PreviousResult` | 前のゲームの結果（1 ゲーム目は null） |
| `IsCataclysm` | 天変地異で、カード交換の代わりに大貧民と大富豪の手札を全て入れ替えたか |
| `History` | このゲームで行われた操作の結果（`DaifugoActionResult`。出した・パスした・選んだ順。カード交換は `ExchangeRecords`） |
| `Clone()` | 今の状態をそのまま写した、別のゲームを作る（複製を進めても元のゲームは変わらない） |
| `SetHand(player, cards)` | プレイヤーの手札を差し替える（テスト・デバッグ用。手番・場などはそのまま。上がったプレイヤーは不可） |
| `SetCurrentPlayer(player)` | 手番を変える（テスト・デバッグ用。場などはそのまま。プレイ中以外・選ぶのを待っている間・上がったプレイヤーは不可） |
| `PlayContext` | 今の場の状況（`DaifugoRules` に渡す `DaifugoPlayContext`） |
| `GetResult()` | このゲームの結果（`Finished` になる前は null） |

### 出す・パスする

| メソッド | 内容 |
| --- | --- |
| `GetLegalPlays(player)` | 今出せる手（手番でなければ空） |
| `FindPlay(player, cards)` | 選んだカードを今出せる場合は、その出し方を返す（出せない場合は null） |
| `FindPlays(player, cards)` | 選んだカードを今出せる出し方を全て返す（ジョーカーの補い方を選ばせる場合に使う。出せない場合は空） |
| `CanPass(player)` | パスできるか（自分の手番で、場にカードが出ている時だけ。偶奇場で出せる手がない時と、大富豪の余裕で必ずパスする手番は、場が空でもパスできる。パス禁止（`IsForcedPlayEnabled`）の場合は、さらに出せる手がない時だけ） |
| `Play(player, cards)` / `Play(player, play)` | カードを出す |
| `Pass(player)` | パスする |
| `GiveCards(player, cards)` | 7 渡しで、次のプレイヤーに渡すカードを選ぶ（`PendingChoice.Count` 枚） |
| `ReturnCards(player, cards)` | 9 戻しで、前のプレイヤーに渡すカードを選ぶ（`PendingChoice.Count` 枚） |
| `PassAroundCards(player, cards)` | K 牧師で、次のプレイヤーに渡すカードを選ぶ（`PendingChoice.Count` 枚。全員が選び終わってから同時に渡す） |
| `DiscardCards(player, cards)` | 10 捨てで、捨てるカードを選ぶ（`PendingChoice.Count` 枚） |
| `BombRanks(player, ranks)` | Q ボンバーで、全員が捨てる数字を選ぶ（重ならない `PendingChoice.Count` 個） |
| `DemandCards(player, target, rank)` | 9 もらいで、カードをもらう相手と数字（ジョーカーなら `CardRank.None`）を選ぶ |
| `GetDemandTargets(player)` | 9 もらいで、player がもらう相手に選べるプレイヤー（他の、まだ上がっていなくて手札が残っているプレイヤー） |
| `CounterEightCut(player, cards)` | 4 止め・10 返し・7 カウンターで、8 切りを返すカードを出す（空なら出さない） |
| `GetEightCutCounters(player)` | 4 止め・10 返し・7 カウンターで、player が今出せる手（player が選ぶのを待っている時だけ） |
| `BlastCards(player, cards)` | 4 爆破で、捨てるカードを選ぶ（`PendingChoice.Count` 枚。選ぶのは場を取ったプレイヤー） |
| `ResolveChoice(player, answer)` | 選ぶのを待っていること（`PendingChoice`）に、選んだもの（`DaifugoChoiceAnswer`）を渡す。種類に応じて上の 8 つと同じことをする |
| `Retire(player)` | リタイアする（途中で抜ける）。手番のプレイヤー（選ぶのを待っている間は、選ぶプレイヤー）だけができる |

`Play()` / `Pass()` / `GiveCards()` / `ReturnCards()` / `DiscardCards()` / `BombRanks()` / `DemandCards()` / `PassAroundCards()` / `CounterEightCut()` / `BlastCards()` / `ResolveChoice()` / `Retire()` は、結果を `DaifugoActionResult` で返します。ゲーム側で演出の順番を決めるのに使ってください。

7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらいが起きると、`Play()` の結果の `PendingChoice`（`DaifugoGame.PendingChoice` と同じ）に、選ぶこと（`DaifugoPendingChoice`）が入ります。
`Kind`（`GiveCards` / `ReturnCards` / `DiscardCards` / `BombRanks` / `DemandCards` / `PassAroundCards` / `EightCutCounter` / `BlastCards`）・`Player`（選ぶプレイヤー）・`Count`（枚数・数字の数）・`Receiver`（7 渡し・9 戻し・K 牧師で受け取るプレイヤー）を持ちます。
選び終わるまで手番は進まず（`CurrentPlayer` はカードを出したプレイヤーのまま。`Play()` / `Pass()` はできない）、
選ぶと続きが進みます。7 と 10 を両方含む手（階段など）は、7 渡し → 9 戻し → 10 捨て → Q ボンバー → 9 もらいの順に選びます。
選ぶ途中で手札がなくなった場合、残りは選びません。
[K 牧師](#ローカルルール)が起きた場合は、その後に、まだ上がっていない全員が、出したプレイヤーから手番の回る順に 1 人ずつ選びます
（`PassAroundCards`。選ぶプレイヤーは `PendingChoice.Player` で読んでください）。選んだカードは全員が選び終わるまで手札に残り、最後に同時に渡します
（`DaifugoActionEvent.CardsPassedAround`、誰が誰に何を渡したかは `RotatedCards`）。
8 切りを [4 止め・10 返し・7 カウンター](#ローカルルール)で返せるプレイヤーがいる場合は、その後に、返せるプレイヤーが手番の回る順に 1 人ずつ選びます
（`EightCutCounter`。`Player` はカードを出したプレイヤーと違うので、選ぶプレイヤーは `PendingChoice.Player` で読んでください）。
[4 爆破](#ローカルルール)は、場が流れた後に、場を取ったプレイヤーが選びます（`BlastCards`）。カードを出した時だけでなく、`Pass()` の結果でも待つことがあります。

`Retire()` は、時間切れや通信の切断などで、途中で抜ける場合に使います（いつ抜けるかは利用側で決めてください）。
リタイアしたプレイヤーは、手札を残したまま抜けて（手番も回らない）、反則上がりと同じく、ゲームが終わると最下位側の順位になります
（反則上がりと合わせて、先に抜けたプレイヤーから最下位、その 1 つ上…の順）。上がりには数えないので、都落ち・下剋上のきっかけにはなりません。
選ぶのを待っている間にリタイアすると、残りは選ばずに（4 止め・10 返し・7 カウンターは出さずに）続きが進みます。
リタイアしたプレイヤーは `DaifugoGame.RetiredPlayers` で読みます。

CPU に選ばせる場合は、`ChoosePendingChoice()` が返す `DaifugoChoiceAnswer` をそのまま `ResolveChoice()` に渡します
（選ぶことの種類が増えても、このコードは変わりません）。
人が選ぶ場合は `DaifugoChoiceAnswer.FromCards(cards)` / `FromRanks(ranks)` / `Pass()`（4 止め・10 返し・7 カウンターを出さない）で作って渡すか、`GiveCards()` などを直接呼びます。

```csharp
DaifugoActionResult result = game.Play(player, play);
while (game.PendingChoice != null)
{
    int chooser = game.PendingChoice.Player;
    DaifugoPlayerView view = DaifugoPlayerView.Create(game, chooser);
    result = game.ResolveChoice(chooser, cpu.ChoosePendingChoice(view));
}
```

| メンバー | 内容 |
| --- | --- |
| `Player` | 操作したプレイヤー |
| `Play` / `IsPass` | 出したカード（パス・選んだ結果・リタイアの場合は null）・パスか（選んだ結果・リタイアはパスではない） |
| `Events` | この操作で起きたこと（`DaifugoActionEvent`。起きた順） |
| `Has(actionEvent)` | この操作で actionEvent が起きたか |
| `IsPlayerFinished` | この操作で上がったか（`Has(DaifugoActionEvent.PlayerFinished)` と同じ） |
| `IsFieldCleared` | 場が流れたか（`Has(DaifugoActionEvent.FieldCleared)` と同じ） |
| `IsGameOver` | ゲームが終わったか（`Has(DaifugoActionEvent.GameOver)` と同じ） |
| `LastPlacePlayer` | ゲームが終わった時、最後まで残って最下位になったプレイヤー（終わっていなければ `NoPlayer`） |
| `NextPlayer` | 次に手番になるプレイヤー（ゲームが終わった場合は `NoPlayer`） |
| `FallenPlayer` | この操作で都落ちしたプレイヤー（いなければ `NoPlayer`） |
| `FinishedPlayers` | この操作で上がったプレイヤー（上がった順。Q ボンバーで、操作したプレイヤー以外が上がることもある） |
| `SkippedPlayers` | 5 スキップで飛ばしたプレイヤー |
| `PendingChoice` | 次に選ぶのを待っていること（なければ null。この時 `NextPlayer` は選ぶプレイヤー） |
| `ResolvedChoice` / `ChosenCards` / `ChosenRanks` | 選んだ結果の場合の、選んだこと・選んだカード（渡した・捨てた）・選んだ数字 |
| `BombedCards` | Q ボンバーで捨てたカード（プレイヤー番号ごと） |
| `RotatedCards` | 手札の回し渡し・A 回し・K 牧師で渡したカード（`Giver`・`Receiver`・`Cards`。起きなければ空） |
| `PickedCards` | K 拾いで取ったカード（プレイヤー番号ごと。起きなければ空） |
| `JokerClaimRecord` | ジョーカー請求で渡したジョーカー（`Giver` が次のプレイヤー、`Receiver` が出したプレイヤー。起きなければ null） |
| `DemandRecord` | 9 もらいで渡したカード（`Giver` が選ばれた相手、`Receiver` が選んだプレイヤー。`DemandCards()` の結果でなければ null） |
| `DiscardedHandCards` | ラッキーセブンで捨てた残りの手札（起きなければ空） |
| `Field` / `ClearedFields` | カードを出した場の番号と、この操作で流れた場の番号（[場を複数にする](#場を複数にする)） |

`DaifugoActionEvent` は次のとおりです。特殊ルールが増えた時は、ここに項目が増えます。

| 値 | 起きること |
| --- | --- |
| `SuitLockStarted` | 縛りになった（同時に場が流れた場合・ゲームが終わった場合は起きない） |
| `ColorLockStarted` | 色縛りになった（同時にスートで縛られた場合・場が流れた場合・ゲームが終わった場合は起きない） |
| `SpadeThreeReturn` | スペ 3 返し |
| `EightCut` | 8 切り |
| `Sandstorm` | 砂嵐 |
| `Ambulance` | 救急車 |
| `LuckySeven` | ラッキーセブン（残りの手札は `DiscardedHandCards`） |
| `Assassination` | 暗殺（場は流れない） |
| `QueenUnlock` | Q 解きで、縛りがなくなった（縛られていた時だけ） |
| `RevolutionToggled` | 革命（階段革命を含む。革命中なら革命返し） |
| `Uprising` | 一揆（革命中なら元に戻る。革命になる手の時は `RevolutionToggled` だけが起きる） |
| `RandomRevolution` | 勝手に革命（出したカードに関係なく起きる革命。革命中なら元に戻る。`RevolutionToggled` と同時に起きると、操作する前の強さに戻る） |
| `ElevenBackStarted` | 11 バックになった（同時に場が流れた場合・ゲームが終わった場合は起きない） |
| `SixReturn` | 6 戻しで、11 バックが終わった（同時に場が流れた場合・ゲームが終わった場合は起きない） |
| `NumberLockStarted` | 数字縛りになった（同時に場が流れた場合・ゲームが終わった場合は起きない） |
| `StepNumberLockStarted` | 差の数字縛りになった（同時に場が流れた場合・ゲームが終わった場合は起きない） |
| `SixBarrierStarted` | 6 バリアになった（6 バリア中に 6 を出した場合・同時に場が流れた場合・ゲームが終わった場合は起きない） |
| `TenSealStarted` | 10 封じになった（10 封じ中に 10 を出した場合・同時に場が流れた場合・ゲームが終わった場合は起きない） |
| `NineReverse` | 9 リバースで、手番の回る向きが変わった |
| `SevenPass` / `NineReturn` / `TenDiscard` / `QueenBomber` / `NineDemand` | 7 渡し・9 戻し・10 捨て・Q ボンバー・9 もらいで、選ぶことになった（`PendingChoice` で選ぶ） |
| `PassAround` | K 牧師で、全員が渡すカードを選ぶことになった（`PendingChoice` で 1 人ずつ選ぶ） |
| `CardsPassedAround` | K 牧師で、全員が選んだカードを同時に渡した（`RotatedCards`） |
| `EightCutCounterChance` | 8 切りを 4 止め・10 返し・7 カウンターで返せるプレイヤーがいて、選ぶことになった（`PendingChoice` で選ぶ） |
| `FourStop` / `TenReturn` / `SevenCounter` | 4 止め・10 返し・7 カウンターをした（出したカードは `ChosenCards`）。7 カウンターで場が流れなくなった場合、8 切りで起きなかった縛りなどがここで起きる |
| `FiveSkip` | 5 スキップで、プレイヤーを飛ばした（`SkippedPlayers`） |
| `PlayerFinished` | 操作したプレイヤーが上がった |
| `ForbiddenFinish` | 反則上がり |
| `PlayerRetired` | 操作したプレイヤーがリタイアした |
| `Gekokujo` | 下剋上（その場でゲームが終わる） |
| `CardCountRanking` | 残り枚数で順位で、残りのプレイヤーの順位を手札の枚数で付けた（続けて `GameOver` が起きる） |
| `DaifugoFall` | 都落ち（誰が落ちたかは `FallenPlayer`） |
| `DaifugoLeeway` | 大富豪の余裕で、前のゲームの大富豪が最初の手番でパスした（パスの結果で起きる） |
| `FieldCleared` | 場が流れた（全員がパスした、または 8 切り・スペ 3 返し・砂嵐・救急車） |
| `HandsRotated` | 手札の回し渡しで、全員が 1 枚ずつ次のプレイヤーに渡した（`RotatedCards`） |
| `JokerClaim` | ジョーカー請求で、次のプレイヤーがジョーカーを渡した（`JokerClaimRecord`。持っていなかった時も起きる） |
| `AceRotation` | A 回しで、全員がランダムに選んだカードを次のプレイヤーに渡した（`RotatedCards`） |
| `KingPickup` | K 拾いで、出したプレイヤー以外が捨て札からカードを取った（`PickedCards`。誰も取れなかった時も起きる） |
| `FourBlast` | 4 爆破で、場を取ったプレイヤーが捨てるカードを選ぶことになった（`PendingChoice` で選ぶ） |
| `GameOver` | ゲームが終わった（この時は `FieldCleared` は起きない） |

`DaifugoActionResult` などの結果の型は、ライブラリが作って返すもので、利用側でコンストラクタは使いません。

### 結果と身分

`GetResult()` が返す `DaifugoGameResult` は、上がった順（`FinishOrder`）と、プレイヤー番号ごとの身分（`Titles`）を持ちます。
`GetPosition(player)` で順位（0 始まり）、`FindPlayer(title)` で指定した身分のプレイヤーを調べられます。
セーブデータなどから前のゲームの結果を作り直す時は、`new DaifugoGameResult(finishOrder)` に上がった順を渡します
（`0` 〜 人数 - 1 のプレイヤー番号を 1 つずつ全て。2 人以上。満たさない場合は `ArgumentException`）。

身分は人数によって次のように決まります（`DaifugoTitles.FromPosition()`）。

| 人数 | 1 位 | 2 位 | … | 最下位の 1 つ上 | 最下位 |
| --- | --- | --- | --- | --- | --- |
| 2 人 | 大富豪 | | | | 大貧民 |
| 3 人 | 大富豪 | 平民 | | | 大貧民 |
| 4 人以上 | 大富豪 | 富豪 | 平民 | 貧民 | 大貧民 |

### エラーの扱い

- 手番以外のプレイヤーの操作、持っていないカード、場に出せないカード、場が空の時のパスは `InvalidOperationException`
- 範囲外のプレイヤー番号は `ArgumentOutOfRangeException`

UI では、ボタンを押せるかどうかを `FindPlay()` / `CanPass()` で先に判定しておくと、例外を避けられます。

## カード交換

`StartNextGame()` で始めたゲームは、`Exchanging` の段階から始まります。

1. 大富豪・富豪は、配られた手札から渡すカードを選び、`GiveExchangeCards(player, cards)` で渡します（この時点では、何を受け取るかは分かりません）
2. 選ぶと同時に、大貧民は大富豪に、貧民は富豪に、手札の一番強いカードを自動で渡します（`GiveExchangeCards()` の中で行われます）
3. 全ての交換が終わると `Playing` になり、`DaifugoRuleSettings.NextGameStart` で決めたプレイヤー（既定は大貧民）から始まります

[天変地異](#ローカルルール)が起きた場合は、交換をせずに大貧民と大富豪の手札を全て入れ替え、すぐに `Playing` になります
（`DaifugoGame.IsCataclysm` が true。入れ替えたカードは `ExchangeRecords` に入ります）。

| 身分 | 枚数 |
| --- | --- |
| 大富豪 ⇔ 大貧民 | 既定は 2 枚（`DaifugoRuleSettings.DaifugoExchangeCardCount`） |
| 富豪 ⇔ 貧民 | 既定は 1 枚（`DaifugoRuleSettings.FugoExchangeCardCount`。4 人以上の場合だけ） |

`With(isExchangeReceiveFirstEnabled: true)` にすると、大富豪・富豪が先にカードを受け取ってから、渡すカードを選びます
（強いカードは `StartNextGame()` の中で渡されます。受け取ったカードをそのまま渡し返すこともできます）。

`With(isReverseExchangeEnabled: true)` にすると、身分の上下を逆にして交換します。大富豪・富豪が手札の一番強いカードを自動で渡し、
大貧民・貧民が渡すカードを `GiveExchangeCards()` で選びます（`PendingExchanges` の `Giver` は大貧民・貧民になります）。
枚数や、先に受け取るかの設定も、逆にした役割で使います。

枚数は `With(daifugoExchangeCardCount: 3)` などで変えられます。0 にすると、その身分どうしは交換しません（両方 0 なら、交換せずにすぐ `Playing` になります）。

| メンバー | 内容 |
| --- | --- |
| `PendingExchanges` | まだ渡していない分（`Giver` が `Receiver` に `CardCount` 枚渡す） |
| `FindPendingExchange(player)` | そのプレイヤーがまだ渡していない分（なければ null） |
| `ExchangeRecords` | 渡したカード（自動で渡した分を含む。渡した順。まだ交換していない分は含まない） |
| `GiveExchangeCards(player, cards)` | 渡すカードを選ぶ。枚数が違う・持っていないカードの場合は `InvalidOperationException` |

```csharp
DaifugoGame game = DaifugoGame.StartNextGame(previousResult, settings, random);

// 自分（プレイヤー 0）が渡す分があれば、選んでもらって渡す
DaifugoExchangeRequest request = game.FindPendingExchange(0);
if (request != null)
{
    game.GiveExchangeCards(0, selectedCards); // selectedCards: request.CardCount 枚
}

// 他のプレイヤーも渡し終わったら、自分が受け取ったカードを表示する
foreach (DaifugoExchangeRecord record in game.ExchangeRecords)
{
    if (record.Receiver == 0)
    {
        // record.Giver から record.Cards を受け取った
    }
}
```

## CPU

CPU は `IDaifugoCpuStrategy` を実装したクラスです。`DaifugoPlayerView` を受け取り、出す手を選びます。

| メソッド | 内容 |
| --- | --- |
| `ChoosePlay(view)` | 出す手を `view.LegalPlays` から選ぶ。パスする場合は null（`view.CanPass` が false の時は必ず選ぶ） |
| `ChooseExchangeCards(view, count)` | カード交換で渡すカードを、`view.Hand` から count 枚選ぶ |
| `ChoosePendingChoice(view)` | カードを出した後に選ぶこと（`view.PendingChoice`）を選ぶ。7 渡し・9 戻し・K 牧師・10 捨ては `DaifugoChoiceAnswer.FromCards()`（`view.PendingChoice.Count` 枚）、Q ボンバーは `FromRanks()`（重ならない `view.PendingChoice.Count` 個）、9 もらいは `FromDemand(target, rank)`、4 爆破は `FromCards()`（`view.PendingChoice.Count` 枚）、4 止め・10 返し・7 カウンターは `FromCards()`（`DaifugoRules.GetEightCutCounters()` のどれか）か `Pass()` で返す |

カードを出した後に選ぶルールが増えても、メソッドは増やさず `ChoosePendingChoice()` で扱います（`DaifugoChoiceKind` に種類が増えます）。
自分で実装する CPU は、知らない種類の場合は例外を投げて構いません。
`IDaifugoCpuStrategy` にメソッドを足すのは、メジャーバージョンを上げる時だけです。

同梱の `DaifugoCpuStrategy` は、種類ごとのメソッド（`ChoosePendingCards(view)` / `ChooseBombRanks(view)` / `ChooseDemand(view)` / `ChooseEightCutCounter(view)`）も公開しています（ヒントの表示などに使えます）。

`DaifugoPlayerView.Create(game, player)` は、そのプレイヤーに見せてよい情報だけを抜き出します。
他のプレイヤーの手札は、枚数（`HandCounts`）しか含みません。

| メンバー | 内容 |
| --- | --- |
| `Player` / `Hand` | 自分のプレイヤー番号と手札 |
| `FieldPlay` / `FieldPlayer` | 場に出ているカードと、最後に出したプレイヤー |
| `HandCounts` | プレイヤー番号ごとの手札の枚数 |
| `FinishOrder` / `PlayedCards` | 上がった順と、このゲームで場に出たカード |
| `LegalPlays` / `CanPass` | 今出せる手（弱い順）と、パスできるか |
| `Settings` | ルール設定（特殊ルールの有無など） |
| `IsRevolution` / `IsElevenBack` / `IsStrengthReversed` | 革命中か、11 バック中か、今の強さが逆か |
| `LockedSuits` / `LockedColors` | 縛られているスート・色縛りで縛られている色の組み合わせ（縛られていなければ空） |
| `IsTenSealed` / `IsSixBarrier` | 10 封じ中か、6 バリア中か |
| `PreviousResult` | 前のゲームの結果（各プレイヤーの身分。1 ゲーム目は null） |
| `FallenPlayer` | 都落ちしたプレイヤー（いなければ `DaifugoGame.NoPlayer`） |
| `ForbiddenFinishPlayers` | 反則上がりしたプレイヤー（反則した順） |
| `RetiredPlayers` | リタイアしたプレイヤー（リタイアした順） |
| `ExchangeRecords` | カード交換のうち、自分が渡した・受け取った分（他のプレイヤーどうしの交換は含まない） |
| `History` | このゲームで行われた操作の結果（行われた順）。7 渡し・9 戻しで渡したカード（`ChosenCards`）は、自分が渡した・受け取った場合だけ見える。K 牧師で選んだカードは、選んだ本人にしか見えない。手札の回し渡し・A 回し・K 牧師（`RotatedCards`）も、自分が渡した・受け取った分だけになる。K 拾いで取ったカード（`PickedCards`）は、自分の分だけ見える |

### 同梱の CPU（DaifugoCpuStrategy）

場に出たカードを数え、手札の上がりやすさを見積もって打ちます（他のプレイヤーの手札は見ません）。

- 山札から自分の手札と場に出たカードを除いたものを、他のプレイヤーが持っているかもしれないカードとして数える
  （例: 2 とジョーカーが出尽くしていれば、A は誰にも返されない）
- 手札を同じ数字の組・階段に分け、誰にも返されない（場を流せる）手と、返されるかもしれない手の数・弱さで見積もる
- 出し切れるなら出す。場を流せる手を出した後、残りを最後の 1 手で出し切れるなら、場を流せる手から出して勝ち切る（上がるまでの手数が少ない出し方を選ぶ）
- 場が空の時は一番弱い手から出す。場にカードがある時は、手が 1 つ減る手があれば出し、ペアを崩す手しかなければパスする
- 場を流せる手（2・ジョーカー・8 切りなど）は温存し、勝ち切れそうになってから使う
- 他のプレイヤーの手札が 2 枚以下になったら止めに行く（場が空なら同じ枚数の手を避け、
  場にカードがあれば強い手で返す）。都落ちが有効で自分が前のゲームの大富豪の時は 3 枚以下で急ぐ
- 特殊ルールに合わせた判断もする（革命は革命後の強さで手札を見積もる、縛りになる手を選ぶ、反則上がりを避けるなど。
  詳しくは `DaifugoCpuStrategy` のコメント）
- カード交換では、ペアや階段を崩さないように、渡した後の手札が一番軽くなるカードを渡す（ジョーカーは渡さない）
- ジョーカーは後で役に立つので、早いうちに単体や穴埋めで使わないようにする
- A 回し・K 拾い・ジョーカー請求・勝手に革命・残り枚数で順位は、起きることを考えずに手を選ぶ

### CPU の強さ

`new DaifugoCpuStrategy(level, random)` で強さ（`DaifugoCpuLevel`）を選べます。引数なしの `new DaifugoCpuStrategy()` は `Strong` です。

| 強さ | 選び方 |
| --- | --- |
| `Strong` | いつもスコアが一番高い手を選ぶ（乱数は不要） |
| `Normal` | スコアの順位で重みをつけてランダムに選ぶ。上位ほど選びやすい（偏り 5）。親の時は、一番強いカード（一番強い数字・ジョーカー）を含む手を、一番良い手でない限り選ばない |
| `Weak` | 同じく、下位ほど選びやすい（偏り -2）。場に出たカードを覚えないので、出尽くしたカードもまだ誰かが持っていると考える |

順位 r（0 が一番上）、候補 n 個の時の重みは `exp(-偏り × r / (n - 1))` です。どの強さでも、上がれる時は上がり、
反則上がりになる手・後で反則上がりになる手は（他に手があれば）選びません。カード交換で渡すカードも、同じように選びます。

### 手のスコア（ヒント機能などに）

`DaifugoCpuStrategy.EvaluateMoves(view)` は、今できる手（出せる手を全てと、パスできるならパス）にスコアをつけ、
スコアの大きい順に返します。`ChoosePlay(view)` は、この先頭の手を選びます。人のプレイヤーの `DaifugoPlayerView` を渡すと、
おすすめの手を出すヒントに使えます。

| `DaifugoMoveEvaluation` のメンバー | 内容 |
| --- | --- |
| `Play` / `IsPass` | 出す手（パスなら null）と、パスか |
| `Score` | スコア（大きいほど良い手） |
| `Reason` | そのスコアにした理由（`DaifugoMoveReason`: 上がれる、勝ち切れる、止める、手札が軽くなる、パス、手札が重くなる、反則上がりになる など） |

```csharp
IReadOnlyList<DaifugoMoveEvaluation> moves = cpu.EvaluateMoves(DaifugoPlayerView.Create(game, humanPlayer));
DaifugoMoveEvaluation hint = moves[0]; // おすすめの手
```

`EvaluateNaturalMoves(views)` は、同じ手を人の目から見て自然な手が先頭になるように並べ替えて返します（スコアは同じです）。
CPU は、階段を残すためにペアを崩す、縛れない方のカードを出す、ジョーカーで補う、などの手を選ぶことがありますが、
ヒントとして見ると不自然なので、そうでない出す手があればそれを先頭にします（その中では弱い手を優先します）。
CPU が一番に選ぶ手が、パス・上がる手・勝ち切る手・上がりそうな人を止める手の時は、`EvaluateMoves` と同じ順です。

```csharp
DaifugoMoveEvaluation hint = cpu.EvaluateNaturalMoves(DaifugoPlayerView.CreateForAllFields(game, humanPlayer))[0];
```

### CPU を差し替える

`IDaifugoCpuStrategy` を実装すると、強さや性格の違う CPU を作れます。

```csharp
public sealed class RandomCpuStrategy : IDaifugoCpuStrategy
{
    private readonly Random _random = new Random();

    public CardPlay ChoosePlay(DaifugoPlayerView view)
    {
        // パスできる時は、ときどきパスする
        if (view.LegalPlays.Count == 0 || (view.CanPass && _random.Next(4) == 0))
        {
            return null;
        }

        return view.LegalPlays[_random.Next(view.LegalPlays.Count)];
    }

    public IReadOnlyList<Card> ChooseExchangeCards(DaifugoPlayerView view, int count)
    {
        return view.Hand.Take(count).ToList(); // 手札は弱い順に並んでいる
    }

    public DaifugoChoiceAnswer ChoosePendingChoice(DaifugoPlayerView view)
    {
        int count = view.PendingChoice.Count;
        switch (view.PendingChoice.Kind)
        {
            case DaifugoChoiceKind.GiveCards:
            case DaifugoChoiceKind.ReturnCards:
            case DaifugoChoiceKind.PassAroundCards:
            case DaifugoChoiceKind.DiscardCards:
            case DaifugoChoiceKind.BlastCards:
                return DaifugoChoiceAnswer.FromCards(view.Hand.Take(count));
            case DaifugoChoiceKind.BombRanks:
                return DaifugoChoiceAnswer.FromRanks(Card.NumberRanks.Take(count));
            case DaifugoChoiceKind.DemandCards:
                int target = Enumerable.Range(0, view.HandCounts.Count)
                    .First(player => player != view.Player && view.HandCounts[player] > 0);
                return DaifugoChoiceAnswer.FromDemand(target, CardRank.Two);
            case DaifugoChoiceKind.EightCutCounter:
                return DaifugoChoiceAnswer.Pass(); // 4 止め・10 返し・7 カウンターは出さない
            default:
                throw new NotSupportedException(view.PendingChoice.Kind.ToString());
        }
    }
}
```

## よくある使い方

### 人がカードを選んで出す

```csharp
// 選んだカードで「出す」ボタンを押せるか
bool canPlay = game.FindPlay(humanPlayer, selectedCards) != null;
bool canPass = game.CanPass(humanPlayer);

// 「出す」ボタン
DaifugoActionResult result = game.Play(humanPlayer, selectedCards);
```

### 出せるカードを目立たせる

```csharp
var playableCards = new HashSet<Card>();
foreach (CardPlay play in game.GetLegalPlays(humanPlayer))
{
    playableCards.UnionWith(play.Cards);
}
// playableCards に含まれない手札を暗く表示する
```

### 演出の順番を決める

```csharp
DaifugoActionResult result = game.Play(player, play);

// 1. 出したカードを場に置く演出（result.Play）
// 2. 特殊ルールの演出（result.Has(DaifugoActionEvent.RevolutionToggled) など。result.Events を順に見てもよい）
// 3. 上がった演出（result.IsPlayerFinished）
// 4. ゲームが終わったら、結果を表示（result.IsGameOver、result.LastPlacePlayer）

result = game.Pass(player);
// 場が流れたら、少し待ってから場を片付ける演出（result.IsFieldCleared）
// その後の手番は result.NextPlayer
```

ライブラリは操作をすぐに反映するため、`Pass()` で場が流れた時点で `game.FieldPlay` は null になっています。
流れる前のカードを表示し続けたい場合は、直前の `result.Play` をゲーム側で覚えておいてください。

### 特定の局面から始める

チュートリアルやデバッグでは、`FromHands()` で配る手札を指定できます。

```csharp
DaifugoGame game = DaifugoGame.FromHands(
    new[]
    {
        CardNotation.ParseCards("S3 H3 D7 JK"),
        CardNotation.ParseCards("S5 S6 S7"),
        CardNotation.ParseCards("C9 H9"),
        CardNotation.ParseCards("D2"),
    },
    startPlayer: 0
);
```

### 先読み・待った（Clone）

`Clone()` で今のゲームを写すと、元のゲームを変えずに手を試せます（先読みする CPU など）。
乱数源は元のゲームと同じものを使うので、手札の回し渡しで渡すカードや、勝手に革命が起きるかは、元のゲームと同じになるとは限りません。
待った（Undo）は、ライブラリでは持たず、操作の前に `Clone()` しておいた状態に戻すことで作れます。

```csharp
var undoStack = new Stack<DaifugoGame>();

undoStack.Push(game.Clone()); // 操作の前に写しておく
game.Play(player, play);

game = undoStack.Pop(); // 待った: 写しておいた状態に戻す
```

`History` には操作の結果が順に残るので、ログや棋譜の表示に使えます（表示する文章は利用側で作ってください）。

### 結果を固定する

`DefaultRandomSource(seed)` に同じシードを渡すと、同じ配り方になります。
独自の乱数を使う場合は、`IRandomSource` を実装してください。

## ルール

基本的な大富豪のルールです。

- 山札は 52 枚＋ジョーカー（既定は 2 枚）。全員に配り切る（人数で割って余る枚数のカードは、配る前にランダムに抜いて、全員の手札を同じ枚数にする。
  ジョーカーは抜かない。`IsEvenDealEnabled` をなしにすると、抜かずに全て配る。山札・配る枚数は `DaifugoRuleSettings` で変えられる）
- カードの強さは 3 < 4 < … < K < A < 2 < ジョーカー
- 1 ゲーム目は ♦3 を持っているプレイヤーから、2 ゲーム目以降は大貧民から始める
  （`StartCard` で♦3 以外のカード、`FirstGameStart` でランダム、`NextGameStart` で大富豪・1 ゲーム目と同じ決め方・ランダムにできる）
- 出し方は、同じ数字の 1 枚以上（ジョーカーを含めてよい。枚数の上限はない）と、階段（同じスートで連続する 3 枚以上）。
  階段は `IsStairsEnabled` でなしにできる（`DaifugoRules` の判定は `DaifugoPlayContext.Settings` で見る）。
  [エンペラー](#ローカルルール)が有効な場合は、エンペラーも出せる
- 場にカードがある時は、同じ形・同じ枚数で、より強いカードしか出せない（同じ強さは出せない）
- ジョーカー 1 枚は、1 枚出しで最強のカードになる
- パスしたら、場が流れるまで出せない（手番が回ってこない）。場が空の時はパスできない。
  `IsPassLockoutEnabled` をなしにすると、パスしても次に手番が回ってきたら出せる
- パス禁止（`IsForcedPlayEnabled`。既定はなし）を有効にすると、出せる手がある時はパスできない。
  ただし、出せる手が全て反則上がりになる時はパスできる
- 手札の回し渡し（`IsHandRotationEnabled`。既定はなし）を有効にすると、場が流れるたびに、まだ上がっていないプレイヤー全員が、
  手札からランダムに選んだ 1 枚を次のプレイヤーに同時に渡す（枚数は変わらない）。全員のパスでも 8 切りなどでも渡し、
  ゲームが終わる時は渡さない。`Play()` などの結果に `HandsRotated` が起き、`GetHand()` は渡した後の手札になる。
  `FromHands()` で使う時は `random` も渡す
- 偶奇場（`IsParityFieldEnabled`。既定はなし）を有効にすると、奇数（A・3・5・7・9・J・K）しか出せない場と、
  偶数（2・4・6・8・10・Q）しか出せない場が、場が流れるたびに入れ替わる（最初は奇数。今の場は `FieldParity`）。
  ジョーカーだけの手はどちらの場でも出せ、階段・エンペラーは出せない。スペ 3 返し・4 止め・10 返し・7 カウンターは場に関係なく出せる。
  場が空の時に出せる手がなければパスでき、次のプレイヤーが代わりに出す。全員が出せなければ、場が流れた扱いで入れ替わる。
  場を複数にする設定（`FieldCount`）とは一緒に使えない
- 勝手に革命（`RandomRevolutionStepPercent`。既定は 0）を 1 以上にすると、誰かがカードを出した時に、出したカードに関係なく、
  ランダムに革命が起きる（革命中なら元に戻る）。確率は 0% から始まり、手番（出す・パス）が進むたびにこの値（%）だけ上がって、
  起きたら 0% に戻る（今の確率は `DaifugoGame.RandomRevolutionPercent`）。出した後から強さが逆になり、`Play()` の結果に
  `RandomRevolution` が起きる。革命（`IsRevolutionEnabled`）が無効でも起きる。CPU は、起きることを考えずに手を選ぶ。
  `FromHands()` で使う時は `random` も渡す
- 大富豪の余裕（`IsDaifugoLeewayEnabled`。既定はなし）を有効にすると、2 ゲーム目以降、前のゲームの大富豪は、そのゲームの最初の手番で必ずパスする
  （出せる手はなく、`IsPassRequired(player)` が true）。最初に出すプレイヤーの時も、場が空のままパスし、次のプレイヤーが代わりに出す。
  パスしたら出せないルールでは、場が流れるまで出せない。5 スキップで飛ばされた時も、最初の手番が終わった扱いになる。パスの結果に `DaifugoLeeway` が起きる
- 最後に出したプレイヤー以外の全員がパスすると、場が流れる。次は最後に出したプレイヤーから
  （そのプレイヤーが上がっていた場合は、その次のプレイヤーから）。
  パスしたら出せないルールでは、カードを出した時に、他に出せるプレイヤー（上がっておらず、パスしていない）がいなければ、すぐに場が流れる
  （`FieldCleared` が起きる）
- 手札がなくなったら上がり。残りが 1 人になったらゲーム終了で、残ったプレイヤーが最下位
- 残り枚数で順位（`IsCardCountRankingEnabled`。既定はなし）を有効にすると、誰かが上がった時点でゲームが終わり、残りのプレイヤーは手札の枚数が少ない順に順位が付く。
  枚数が同じなら、残りのカードが弱い方が上（一番強いカードから順に比べる。終わった時点の強さの向きで、ジョーカーは最強）、それも同じなら上がったプレイヤーの次から席順。
  同時に複数人が上がった場合（Q ボンバーなど）は、上がった全員の順位を付けてから終わる。下剋上が起きた場合は下剋上の順位になり、
  都落ち・反則上がり・リタイアしたプレイヤーは、残りのプレイヤーより下になる。反則上がり・リタイアでは終わらない。結果に `CardCountRanking` / `GameOver` が起きる
- 2 ゲーム目以降は、ゲームの前に身分によるカード交換をする

### 特殊ルール

既定（`DaifugoRuleSettings.Default`）では片縛り・階段革命・6 戻し以外は全て有効です。`DaifugoRuleSettings` でルールごとに切り替えられます（`Basic` は全て無効）。

- 8 切り（`IsEightCutEnabled`）: 8 の 1 枚出し・複数枚出し（ジョーカーで補った 8 も含む）をすると、
  その場で場が流れ、出したプレイヤーから再開する（上がっていた場合は、その次のプレイヤーから）。8 を含む階段は 8 切りにならない（公式ルールと同じ）。
  `DaifugoActionResult` に `EightCut` / `FieldCleared` が起きる。8 切りになる手かは `DaifugoRules.CausesEightCut()` で判定できる。起きる数字は変えられる（[特殊カードの数字を変える](#特殊カードの数字を変える)）
- 革命（`IsRevolutionEnabled`）: 同じ数字を 4 枚以上（ジョーカーを含めてよい）出すと、出した後からカードの強さが逆になる
  （3 が最強、2 が最弱。ジョーカーだけの手は最強のまま）。出した 4 枚そのものは革命前の強さで判定する。
  場が流れても続き、ゲームが終わるまで続く（次のゲームには持ち越さない）。革命中にもう一度起こすと元に戻る（革命返し）。
  今の状態は `DaifugoGame.IsRevolution`、起きたかは `DaifugoActionResult.Has(DaifugoActionEvent.RevolutionToggled)` で読む。
  `DaifugoRules` の `CanBeat()` / `FindPlay()` / `GetLegalPlays()` は `DaifugoPlayContext.IsStrengthReversed`、`GetStrength()` は `isReversed` で強さが逆かどうかを受け取る
- 階段革命（`IsStairsRevolutionEnabled`。既定はなし）: 4 枚以上の階段（ジョーカーを含めてよい）を出すと革命になる。
  革命とは別のルールで、片方だけ有効にしてもよい（階段が無効なら起きない）。
  起きることは同じ数字の 4 枚出しの革命と同じ（`RevolutionToggled`）。階段革命になる手かは `DaifugoRules.IsStairsRevolutionPlay()` で判定できる
- 縛り（`IsSuitLockEnabled`）: 場に出ている手と同じスートの手を続けて出すと縛りになり、場が流れるまで（8 切りを含む）
  そのスートの手しか出せない。縛りになるのは、ジョーカーを含まない 1 枚出し・複数枚出しどうしでスートの組み合わせが同じ場合と、
  同じスートの階段どうし（ジョーカーを含んでよい）の場合。縛り中は、ジョーカーはどのスートの代わりにもなる。
  縛られたスートは `DaifugoGame.LockedSuits`、縛りになったかは `DaifugoActionResult.Has(DaifugoActionEvent.SuitLockStarted)` で読む。
  `DaifugoRules` の `CanBeat()` / `FindPlay()` / `GetLegalPlays()` は `DaifugoPlayContext.LockedSuits` で縛りを受け取る
- 片縛り（`IsPartialSuitLockEnabled`）: 縛りに加えて、2 枚以上の複数枚出しで、スートの一部だけが同じでも、同じスートで縛りになる
  （例: ♠♥ の上に ♠♦ を出すと♠縛り）。片縛り中は、縛られたスートを全て含む手しか出せない（残りのカードのスートは何でもよい。
  足りないスートはジョーカーで補える）。縛りの動きも含むので、縛りが無効でもこれだけで使える。
  縛りだけが有効な場合は、スートの組み合わせが全て同じ時だけ縛りになる（全縛り）
- 11 バック（`IsElevenBackEnabled`）: J を含む手（1 枚出し・複数枚出し・階段。ジョーカーで補った J も含む）を出すと、
  出した後から場が流れるまでカードの強さが逆になる（ジョーカーだけの手は最強のまま）。出した手そのものは逆になる前の強さで判定する。
  11 バック中に J を出しても変わらない。革命中に 11 バックすると、場が流れるまで元の強さに戻る。
  `DaifugoGame.IsElevenBack` で 11 バック中か、`IsStrengthReversed` で今の強さが逆か（革命と 11 バックのどちらか一方だけが起きているか）を読む。
  11 バックになったかは `DaifugoActionResult.Has(DaifugoActionEvent.ElevenBackStarted)` で読む。起きる数字は変えられる（`ElevenBackRanks`）
- 6 戻し（`IsSixReturnEnabled`。既定はなし）: 11 バック中に 6 を含む手（ジョーカーで補った 6 も含む）を出すと、出した後から 11 バックが終わる。
  出した手そのものは 11 バック中の強さで判定する。J と 6 を両方含む手（階段など）を 11 バック中に出した場合も終わる。
  `DaifugoActionResult` に `SixReturn` が起きる（8 切りなどで同時に場が流れた場合は起きない）
- スペ 3 返し（`IsSpadeThreeReturnEnabled`）: 場がジョーカーだけの手の時に、♠3 を同じ枚数出してジョーカーに勝てる
  （普通の山札では♠3 は 1 枚なので、ジョーカー 1 枚の時だけ。山札に♠3 を増やすと、ジョーカー 2 枚に♠3 を 2 枚出して返せる。ジョーカーは♠3 の代わりにならない）
  （ジョーカーは♠3 の代わりにならない。革命中・11 バック中もできる。縛り中は♠縛りの時だけ）。返せるカードは変えられる（`SpadeThreeReturnCards`）。
  出すと場が流れ、出したプレイヤーから再開する（上がっていた場合は、その次のプレイヤーから）。
  `DaifugoActionResult` に `SpadeThreeReturn` / `FieldCleared` が起きる
- 都落ち（`IsDaifugoFallEnabled`）: 2 ゲーム目以降、前のゲームの大富豪以外のプレイヤーが最初に上がると、
  大富豪はその場で抜ける（手札は残したまま、手番も回らない）。残りのプレイヤーで続け、ゲームが終わると大富豪は最下位（大貧民）になる。
  都落ちしたプレイヤーは `DaifugoGame.FallenPlayer` / `DaifugoActionResult.FallenPlayer` で読む（`IsFinished()` は true になる）。
  ゲームが終わった時の `DaifugoActionResult.LastPlacePlayer` は最後まで残ったプレイヤーで、都落ちがあった場合は最下位の 1 つ上になる。
  `DaifugoGame.FromHands()` に `previousResult` を渡すと、手札を指定したゲームでも都落ちを試せる
- 禁止上がり（`IsForbiddenFinishEnabled`）: 次のカードを含む手で上がると反則上がりになる。
  ジョーカー、一番強い数字（2。革命中・11 バック中など強さが逆の時は 3）、8 切りが有効な時の 8（`EightCutRanks` を変えた場合はその数字）、スペ 3 返しに使う♠3（`SpadeThreeReturnCards` を変えた場合はそのカード）。
  反則上がりしたプレイヤーは上がりと認められず、その場で抜けて（手番も回らない）、ゲームが終わると最下位になる。
  2 人以上が反則上がりした場合は、先に反則したプレイヤーから最下位、その 1 つ上…の順になる。
  反則上がりは上がりに数えないので都落ちのきっかけにならず、都落ちしたプレイヤーがいる場合は、そのプレイヤーより下になる。
  出したカードは普通に場に残る（8 切りなどの効果も起きる）。
  反則上がりになるかは `DaifugoGame.IsForbiddenFinish()`、出すと残りが禁止のカードだけになるか（後で反則上がりになる手）は
  `LeavesOnlyForbiddenCards()` で判定できる。反則上がりしたかは `DaifugoActionResult.Has(DaifugoActionEvent.ForbiddenFinish)`、
  反則上がりしたプレイヤーは `DaifugoGame.ForbiddenFinishPlayers` で読む

### ローカルルール

次のルールは、既定（`Default`）でも `Basic` でもなしです。`With()` で有効にします。
5 スキップ・7 渡し・9 戻し・K 牧師・10 捨て・Q ボンバー・ジョーカー請求・A 回し・K 拾い・4 爆破の枚数は、出した手の中でその数字として出したカードの枚数
（複数枚出しはその枚数、階段は 1 枚。ジョーカーで補った分も含む。`DaifugoRules.GetRankCount()`）です。

- 5 スキップ（`IsFiveSkipEnabled`）: 5 を含む手を出すと、5 の枚数だけ、次のプレイヤーから順に飛ばす。
  飛ばされたプレイヤーはパスした扱い（パスしたら出せないルールでは、場が流れるまで出せない）。
  全員を飛ばすと場が流れ、出したプレイヤーから再開する。8 切りなどで場が流れる場合は飛ばさない
- 7 渡し（`IsSevenPassEnabled`）: 7 を含む手を出すと、7 の枚数（残りの手札の枚数まで）だけ、手札から選んだカードを、
  手番の回る向きで次の（まだ上がっていない）プレイヤーに渡す（`GiveCards()`）。渡して手札がなくなったら上がり
- 9 戻し（`IsNineReturnEnabled`）: 9 を含む手を出すと、9 の枚数（残りの手札の枚数まで）だけ、手札から選んだカードを、
  手番の回る向きで前の（まだ上がっていない）プレイヤーに渡す（`ReturnCards()`）。7 渡しと渡す向きが逆なだけで、それ以外は同じ。
  9 リバースと同じ手で起きた場合は、向きが変わった後の前のプレイヤーに渡す
- 9 もらい（`IsNineDemandEnabled`）: 9 を含む手を出すと、他のまだ上がっていないプレイヤーを 1 人と、数字（またはジョーカー）を 1 つ選ぶ
  （`DemandCards()`。9 の枚数にかかわらず 1 回）。選ばれたプレイヤーは、その数字のカードを全て出したプレイヤーに渡す（持っていなければ何も起きない。
  渡したカードは結果の `DemandRecord` で、全員に見える）。渡して手札がなくなったプレイヤーは上がる。出したプレイヤーが 9 で上がった場合は起きない
- K 牧師（`IsPassAroundEnabled`）: K を含む手を出すと、まだ上がっていない全員が、K の枚数（それぞれの手札の枚数まで）だけ手札から選んだカードを、
  手番の回る向きで次の（まだ上がっていない）プレイヤーに同時に渡す（`PassAroundCards()`）。何を受け取るかは、選んだ後に分かる。
  出したプレイヤーが K で出し切った場合は起きない。7 渡しなど出したプレイヤーが選ぶことの後、4 止めなどの前に選ぶ
- 9 リバース（`IsNineReverseEnabled`）: 9 を含む手を出すと、場が流れるまで手番の回る向きが逆になる（逆の時に出すと元に戻る）。
  場が流れた時の次のプレイヤー（場に出したプレイヤーが上がっていた場合）は、流れる前の向きで決める
- 10 捨て（`IsTenDiscardEnabled`）: 10 を含む手を出すと、10 の枚数（残りの手札の枚数まで）だけ、手札から選んだカードを捨てる
  （`DiscardCards()`。捨てたカードは `PlayedCards` に加わる）。捨てて手札がなくなったら上がり
- Q ボンバー（`IsQueenBomberEnabled`）: Q を含む手を出すと、Q の枚数だけ数字を選び（`BombRanks()`）、まだ上がっていない全員が、
  その数字のカードを全て捨てる（ジョーカーは捨てない。捨てたカードは `PlayedCards` に加わる）。
  手札がなくなったプレイヤーは上がる（選んだプレイヤーから、手番の回る順に）
- 数字縛り（`IsNumberLockEnabled`）: ジョーカーだけでない複数枚出し（1 枚出しを含む）で、場の手より今の強さの向きで 1 つ強い数字の手
  （同じ枚数）が出ると数字縛りになり、場が流れるまで、さらに 1 つ強い数字の手しか出せない（強さは比べない）。
  ジョーカーだけの手は、次の数字の代わりに出せる。階段では起きない。縛られた数字は `DaifugoGame.LockedRank`、
  縛りになったかは `Has(DaifugoActionEvent.NumberLockStarted)` で読む。`DaifugoRules` は `DaifugoPlayContext.LockedRank` で受け取る。
  スートの縛りと同時に起きることもある
- 差の数字縛り（`IsStepNumberLockEnabled`）: 数字縛りの差を広げたルール。場の手よりちょうど `StepNumberLockSteps`（既定は 2）だけ強い数字の手が
  出ると縛りになり、場が流れるまで、さらに同じ差だけ強い数字の手しか出せない（例: 9 → J と出たら、次は K、その次は 2 だけ）。
  差は `With(stepNumberLockSteps: new[] { 1, 2, 3 })` のように変えられ、複数にするとどの差でも縛りになる
  （縛られた後は、縛りになった時の差のまま。例: 5 → 8 と出たら、次は J）。それ以外は数字縛りと同じで、縛りになったかは
  `Has(DaifugoActionEvent.StepNumberLockStarted)`、差は `LockedRankStep` で読む。
  数字縛りと両方有効にした場合は、先に起きた方の差で、場が流れるまで縛られる（1 つ差がどちらにも当てはまる時は、数字縛りになる）
- 下剋上（`IsGekokujoEnabled`）: 2 ゲーム目以降（3 人以上）、前のゲームの大貧民が最初に上がると、その場でゲームが終わり、
  順位は前のゲームと逆になる（全員の身分が入れ替わる）。都落ちより優先する。反則上がりは上がりに数えないので起きない
- 砂嵐（`IsSandstormEnabled`）: 3 を 3 枚（ジョーカーで補ってよい）出すと、その場で場が流れ、出したプレイヤーから再開する。
  場の 3 枚出しの上には、強さ（革命中かどうかや数字縛り）に関係なく出せる（縛りには従う）。
  `DaifugoActionResult` に `Sandstorm` / `FieldCleared` が起きる。起きる数字は変えられる（`SandstormRanks`）
- 救急車（`IsAmbulanceEnabled`）: 9 を 2 枚（ジョーカーで補ってよい）出すと、その場で場が流れ、出したプレイヤーから再開する。
  出せるかは普段どおり強さで判定する（場が 10 以上の 2 枚出しなら出せない）。`DaifugoActionResult` に `Ambulance` / `FieldCleared` が起きる。
  起きる数字は変えられる（`AmbulanceRanks`）
- 天変地異（`IsCataclysmEnabled`）: 2 ゲーム目以降、配った時に大貧民の手札が 10 以下の数字だけ（ジョーカーを含まない）なら、
  カード交換の代わりに大貧民と大富豪の手札を全て入れ替える（富豪と貧民の交換もしない）。数字は変えられる（`CataclysmRanks`）。詳しくは[カード交換](#カード交換)
- エンペラー（`IsEmperorEnabled`）: スートが全て違う、数字が連続する 4 枚（例: ♣6 ♥7 ♦8 ♠9。ジョーカーで抜けている数字・スートを補ってよい）を
  `PlayType.Emperor` として出せる。エンペラーには、より強い（一番弱い数字が強い）エンペラーでだけ返せる。縛りにはならない。
  J を含めば 11 バックになるなど、数字による効果は階段と同じように起きる（8 を含んでも 8 切りにはならない）
- 色縛り（`IsColorLockEnabled`）: 場に出ている手と同じ色（♠♣ が黒、♥♦ が赤）の組み合わせの手を続けて出すと色縛りになり、場が流れるまで
  その色の組み合わせの手しか出せない（例: ♠♥ の上に ♣♦ を出すと黒赤縛りで、次は黒と赤を 1 枚ずつ含む 2 枚出し）。
  縛りになる条件は縛りと同じで、スートの代わりに色で比べる（縛り中は、ジョーカーは足りない色の代わりになる）。
  スートで縛られている時と、同じ手でスートの縛りになった時は、色縛りにはならない。縛られた色は `DaifugoGame.LockedColors`
  （`DaifugoPlayContext.LockedColors`）、なったかは `Has(DaifugoActionEvent.ColorLockStarted)` で読む。スートの色は `DaifugoRules.GetColor()` で調べられる
- 一揆（`IsUprisingEnabled`）: 2 ゲーム目以降、前のゲームの大貧民は、同じ数字の 3 枚以上（ジョーカーを含めてよい）で革命を起こせる。
  革命が無効でも使える。革命になる手（革命が有効で 4 枚以上）は普通の革命として起き、一揆は起きない（同じ手で 2 回入れ替わらない）。
  起きたかは `Has(DaifugoActionEvent.Uprising)`、一揆になる手かは `DaifugoRules.CausesUprising(play, settings, title)` で判定できる
- ラッキーセブン（`IsLuckySevenEnabled`）: 7 をちょうど 3 枚（ジョーカーで補ってよい）出すと、残りの手札を全て捨てて、その場で上がる
  （捨てたカードは `PlayedCards` に加わり、結果の `DiscardedHandCards` で読む。`LuckySeven` が起きる）。手札が残らないので、7 渡しなどは起きない。
  反則上がりになるのは、出した 3 枚で手札がなくなる時に、普通の上がりと同じく禁止のカードで上がった場合だけ。数字は変えられる（`LuckySevenRanks`）
- 暗殺（`IsAssassinationEnabled`）: 一番強い数字（通常の山札では 2。強さが逆の時は 3）の組の上に、一番弱い数字（強さが逆の時は 2）の同じ枚数の組を、
  強さに関係なく出せる（ジョーカーで補ってよい。ジョーカーだけの手は含まない）。場は流れない。縛り・10 封じ・偶奇場は守り、数字縛り中は起きない。
  起きたかは `Has(DaifugoActionEvent.Assassination)`、判定は `DaifugoRules.CausesAssassination(play, context)`。数字は `StrongestRank` / `WeakestRank` で決まる
- Q 解き（`IsQueenUnlockEnabled`）: 縛り（スート・色・数字）がある時に Q を含む手（ジョーカーで補った Q も含む）を出すと、出した後は縛りがなくなる
  （Q を出す時は、今の縛りを守る）。Q の手で新しく縛りになる場合も、縛りにならない。10 封じは解かない。
  縛りを解いた時だけ `QueenUnlock` が起きる。数字は変えられる（`QueenUnlockRanks`）
- ジョーカー請求（`IsJokerClaimEnabled`）: 4 を含む手を出すと、手番の回る向きで次の（まだ上がっていない）プレイヤーは、持っているジョーカーを
  出した 4 の枚数まで、出したプレイヤーに渡す（持っていなければ何も渡さない）。渡したものは結果の `JokerClaimRecord` で、全員に見える（`JokerClaim` が起きる）。
  ジョーカーを渡して手札がなくなったプレイヤーは上がる。出したプレイヤーが 4 で上がった場合・ゲームが終わる場合は起きない。
  A 回し・K 拾いより先に起きる。数字は変えられる（`JokerClaimRanks`）
- A 回し（`IsAceRotationEnabled`）: A を含む手を出すと、まだ上がっていない全員が、手札からランダムに選んだ A の枚数分のカード（手札がそれより少なければ全部）を、
  手番の回る向きで次のプレイヤーに同時に渡す。7 渡しなどを選び終わった後、場が流れる前に起き、ゲームが終わる時は起きない。
  渡したカードは結果の `RotatedCards` で読む（`AceRotation` が起きる。手札の回し渡しも起きた場合は、A 回しの分が先に並ぶ）。
  `FromHands()` で使う時は `random` も渡す。数字は変えられる（`AceRotationRanks`）
- K 拾い（`IsKingPickupEnabled`）: K を含む手を出すと、出したプレイヤー以外のまだ上がっていないプレイヤーが、出したプレイヤーの次から手番の回る順に、
  捨て札から K の枚数だけランダムにカードを取る（捨て札がなくなったら、そこで終わる）。捨て札は、場に出たカード（`PlayedCards`）のうち今の場にないもの
  （場にあるカードは `DaifugoField.Cards`）で、K 拾いの数字のカードは取らない（ジョーカーは取れる）。取ったカードは `PlayedCards` から除かれ、
  結果の `PickedCards` で読む（`KingPickup` が起きる。誰も取れなかった時も起きる）。A 回しの後に起き、ゲームが終わる時は起きない。
  `FromHands()` で使う時は `random` も渡す。数字は変えられる（`KingPickupRanks`）
- 4 爆破（`IsFourBlastEnabled`）: 4 を含む手（ジョーカーで補った 4 も含む）で場を取る（その手が場の一番上のまま場が流れる）と、そのプレイヤーは次に出す前に、
  出した 4 の枚数だけ、手札から選んだカードを捨てる（`BlastCards()`。捨てたカードは `PlayedCards` に加わる）。場の流れ方は問わない（全員のパス・8 切りなど・4 止め）。
  場が流れた後（手札の回し渡しの後）に `PendingChoice`（`BlastCards`。選ぶのは場を取ったプレイヤー）で待つので、`Pass()` の結果でも待つことがある（`FourBlast` が起きる）。
  捨てて手札がなくなったら上がり、次のプレイヤーが出す。そのプレイヤーが上がっていた時・ゲームが終わる時・6 バリア中に出した手では起きない。
  数字は変えられる（`FourBlastRanks`）
- 4 止め（`IsFourStopEnabled`。8 切りが有効な時だけ）: 誰かが 8 切りをした時、手番に関係なく、出た 8 の枚数の 2 倍の 4（ジョーカーで補ってよい）を出せる。
  出すと、4 止めをしたプレイヤーが場を流し、そのプレイヤーから再開する（上がった場合は、その次のプレイヤーから）。
  数字は変えられる（`FourStopRanks`）
- 10 返し（`IsTenReturnEnabled`。8 切りが有効な時だけ）: 誰かが 8 切りをした時、手番に関係なく、出た 8 と同じスートの 10 を同じ枚数出せる
  （例: ♠8 には♠10、♠8 ♥8 には♠10 ♥10。ジョーカーで補ってよく、8 の代わりのジョーカーの分はどのスートの 10 でもよい）。
  出すと 4 止めと同じく、10 返しをしたプレイヤーが場を流し、そのプレイヤーから再開する（上がった場合は、その次のプレイヤーから）。
  数字は変えられる（`TenReturnRanks`）
- 7 カウンター（`IsSevenCounterEnabled`。8 切りが有効な時だけ）: 誰かが 8 切りをした時、手番に関係なく♦7 を 1 枚出せる。
  出すと 8 切りが取り消され（場は流れない。8 切りで起きなかったことにした縛りなどは、この時に起きる）、
  8 を出したプレイヤーの次のプレイヤーから続ける。カードは変えられる（`SevenCounterCards`）
- 4 止め・10 返し・7 カウンターは、返せるカードを持っているプレイヤーにだけ、8 を出したプレイヤーの次から手番の回る順に、
  出すかどうかを選ばせる（`PendingChoice` の `EightCutCounter`。`CounterEightCut()` で選ぶ）。誰かが出したら、残りのプレイヤーは選ばない。
  8 を出したプレイヤーが 7 渡しなどで選ぶことがある場合は、その後に選ぶ。8 を出したプレイヤーが手札を出し切った場合は返せない。
  返すカードで手札を出し切った場合、禁止のカードを含んでいれば反則上がりになる
- 10 封じ（`IsTenSealEnabled`）: 10 を含む手（ジョーカーで補った 10 も含む）を出すと、場が流れるまで、一番強い数字（通常の山札では 2、
  強さが逆の時は 3）とジョーカーを含む手を出せなくなる。封じられる数字は判定する時の強さの向きで決まるので、途中で革命や 11 バックが起きると入れ替わる。
  今の状態は `DaifugoGame.IsTenSealed`、なったかは `Has(DaifugoActionEvent.TenSealStarted)` で読む。`DaifugoRules` は `DaifugoPlayContext.IsTenSealed` で受け取る。
  数字は変えられる（`TenSealRanks`）
- 6 バリア（`IsSixBarrierEnabled`）: 6 を含む手（ジョーカーで補った 6 も含む）を出すと、場が流れるまで、その後に出した手の特殊カードの効果が起きなくなる。
  起きなくなるのは 8 切り・革命（階段革命）・一揆・11 バック・6 戻し・スペ 3 返し・砂嵐・救急車・10 封じ・5 スキップ・7 渡し・9 戻し・9 もらい・K 牧師・9 リバース・10 捨て・Q ボンバー・
  ラッキーセブン・暗殺・Q 解き・ジョーカー請求・A 回し・K 拾い・4 爆破
  （スペ 3 返し・砂嵐は、強さに関係なく出せることも含む。8 切りが起きないので 4 止め・10 返し・7 カウンターもない）。
  縛り・数字縛り（手の並びで決まるルール）と、勝手に革命は起きる。6 バリアになった手そのものの効果は起き、すでに起きている状態（11 バックなど）はそのまま続く。
  6 バリア中は、どのカードで上がっても反則上がりにならない（ジョーカー・一番強い数字も含め、禁止上がりの判定を全て外す）。
  今の状態は `DaifugoGame.IsSixBarrier`、なったかは `Has(DaifugoActionEvent.SixBarrierStarted)` で読む。`DaifugoRules` は `DaifugoPlayContext.IsSixBarrier` で受け取る。
  数字は変えられる（`SixBarrierRanks`）

## ライブラリと利用側の役割

ゲームとして見せる部分以外は、全てライブラリが持ちます。

- ライブラリ: 大富豪のルール（出せるか・何が起きるか・順位）、ルールに関わる計算（配るのに必要な枚数、ジョーカーが代わりになっている数字など）、CPU の考え方と強さを持ちます
- 利用側: それをどう使うか・どう設定するか・どう表現するかを持ちます（どのルール・強さで遊ぶかの選択、画面への表示、文章（ルール名・メッセージ・身分の名前など）、演出、入力、保存）

そのため、ライブラリの `ToString()` はデバッグ用の文字列（英数字。例: `Player 0: Group(S8) [EightCut, FieldCleared]`）で、
表示用の文章は返しません。表示する時は、`DaifugoActionEvent` や `DaifugoTitle` などの値から利用側で文章を作ってください。

## 制限事項

- [特殊ルール](#特殊ルール)・[ローカルルール](#ローカルルール)に書いたもの以外のローカルルールには対応していません
- ゲームをまたぐ進行（何ゲーム続けるか、得点の集計）や、Undo の仕組み・セーブデータの形式は持ちません（`Clone()` と `History` を使って利用側で作れます）
- CPU は先読み（他のプレイヤーの手を読んだシミュレーション）はしません
- コード内のコメントは日本語です

## テスト

`Tests/` に NUnit のテストがあります。ライブラリ本体はテストに依存しないため、不要であればコピーしなくて構いません。

テストは内部クラスも参照するため、テストを含むアセンブリの名前を `Zizo.Daifugo.Tests` にしてください
（`AssemblyInfo.cs` の `InternalsVisibleTo` で指定しています。別の名前にする場合は、こちらも合わせて変更してください）。

- **Unity**: `Tests/` もコピーし、ライブラリ本体のフォルダに Assembly Definition を作成します
  （テストのアセンブリから参照するために必要です）。次に `Tests/` に `Zizo.Daifugo.Tests` という名前の EditMode 用
  Assembly Definition を作成し、ライブラリ本体の Assembly Definition と NUnit（Test Framework）を参照すると、
  Test Runner ウィンドウから実行できます。
- **dotnet**: リポジトリの直下に、次のようなテストプロジェクトを作成して `dotnet test` で実行できます
  （`TargetFramework` は環境に合わせてください）。テストは NUnit 3 の書き方のため、NUnit は 3.x を使ってください。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <AssemblyName>Zizo.Daifugo.Tests</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.8.0" />
    <PackageReference Include="NUnit" Version="3.14.0" />
    <PackageReference Include="NUnit3TestAdapter" Version="4.5.0" />
  </ItemGroup>
</Project>
```

テストでは、手札や場を `CardNotation` の文字で書き、`DaifugoGame.FromHands()` で局面を作ります。

```csharp
DaifugoGame game = DaifugoGame.FromHands(
    new[] { "S3 S4", "S5 S6", "S7 S8", "S9 S10" }
        .Select(hand => (IReadOnlyList<Card>)CardNotation.ParseCards(hand))
        .ToList(),
    startPlayer: 0
);
```

## ライセンス

[MIT License](LICENSE)

---

## English summary

A rule engine and simple CPU player for Daifugo (also known as Daihinmin or "President"), the Japanese climbing card
game, written in plain C# with no dependency on UnityEngine.
It covers cards and the deck, play validation (singles, same-rank groups, and runs of 3+ consecutive cards of the same
suit, with the joker as a wildcard), legal-play enumeration, turn/pass/trick-clearing flow, finishing order and titles
(Daifugo, Fugo, Heimin, Hinmin, Daihinmin), and the card exchange between games.

- `DaifugoGame` runs one game: `StartFirstGame()` deals and starts with the holder of the ♦3; `StartNextGame()` deals,
  performs the card exchange based on the previous titles (the richer players choose cards from their dealt hand with
  `GiveExchangeCards()`, which swaps them for the poorer players' strongest cards; with `IsExchangeReceiveFirstEnabled` the
  richer players receive first and then choose; with `IsReverseExchangeEnabled` the roles are swapped: the richer players
  give their strongest cards and the poorer players choose), and starts with the Daihinmin. The starting player
  is configurable (`DaifugoRuleSettings.FirstGameStart`: holder of `StartCard` (any card, ♦3 by default) / random;
  `NextGameStart`: Daihinmin / Daifugo / same as the first game / random).
- By default a player who passes cannot play again until the trick is cleared (`IsPassLockoutEnabled`).
- With `FieldCount` of 2 or more (1 by default) there are several independent fields and each turn goes to one of them; a
  field clears when the turn returns to the player who played its top cards. Use `DaifugoGame.Fields`, the `field`
  arguments, and `DaifugoCpuStrategy.ChooseMove()`.
- With `IsForcedPlayEnabled` (off by default) a player who has a legal play cannot pass, unless every legal play would be
  a forbidden finish.
- With `IsHandRotationEnabled` (off by default) every active player simultaneously passes one random card to the next
  player each time a field clears (`DaifugoActionResult.RotatedCards`).
- With `IsParityFieldEnabled` (off by default) the field alternates between odd ranks only (A 3 5 7 9 J K, first) and even
  ranks only (2 4 6 8 10 Q) each time it clears (`DaifugoGame.FieldParity`). Jokers alone fit both; stairs and emperors
  cannot be played. A leader with no legal play may pass the lead; if nobody can lead, the parity flips.
- With `RandomRevolutionStepPercent` (0 by default) a revolution can randomly occur on any play, whatever the cards are
  (`DaifugoActionEvent.RandomRevolution`). The chance (`DaifugoGame.RandomRevolutionPercent`) starts at 0%, rises by this
  value every turn (play or pass), and resets to 0% when it occurs. The CPU does not take this into account.
- `Play()` / `Pass()` return a `DaifugoActionResult` whose `Events` list (`DaifugoActionEvent`: 8-cut, revolution,
  player finished, field cleared, game over, etc., in order of occurrence) lets the game side sequence its animations.
- `DaifugoRules` checks plays against a `DaifugoPlayContext` (field play, reversed strength, locked suits, and rule
  settings); get the current one from `DaifugoGame.PlayContext`.
- `DaifugoRuleSettings` has no public constructor: start from `Default` or `Basic` and change values with `With()` using
  named arguments (the joker count is part of the deck: `With(deck: Deck.Create(jokerCount))`).
- The CPU (`IDaifugoCpuStrategy`, default `DaifugoCpuStrategy`) only sees a `DaifugoPlayerView`, which never contains
  other players' hands (`Settings.FixedDealCards` is emptied there). The `Weak` level does not remember the cards played.
- Randomness goes through `IRandomSource`, so results can be fixed with a seed.
- Optional special rules: 8-cut (`DaifugoRuleSettings.IsEightCutEnabled`), revolution (`IsRevolutionEnabled`), suit
  lock (`IsSuitLockEnabled`, with optional partial suit lock `IsPartialSuitLockEnabled`), number lock (`IsNumberLockEnabled`), step number lock (`IsStepNumberLockEnabled`, steps set by `StepNumberLockSteps`),
  5-skip, 7-pass, 9-return (pass cards to the previous player), 9-demand (take every card of a named rank from a chosen player), K pass-around (everyone passes cards to the next player at once), 9-reverse, 10-discard, Q-bomber (`IsFiveSkipEnabled` etc.; 7/9-return/10/Q make the player choose via
  `GiveCards()` / `ReturnCards()` / `DiscardCards()` / `BombRanks()` / `DemandCards()` / `PassAroundCards()` while `PendingChoice` is set), gekokujo (`IsGekokujoEnabled`), Jack back (`IsElevenBackEnabled`), spade-3 return (`IsSpadeThreeReturnEnabled`), Daifugo fall /
  miyako-ochi (`IsDaifugoFallEnabled`), forbidden finishing cards (`IsForbiddenFinishEnabled`), stairs revolution
  (`IsStairsRevolutionEnabled`), 6-return ending Jack back (`IsSixReturnEnabled`), sandstorm (three 3s; `IsSandstormEnabled`),
  ambulance (two 9s; `IsAmbulanceEnabled`), cataclysm (hand swap before the exchange; `IsCataclysmEnabled`), emperor
  (4 consecutive ranks of different suits, `PlayType.Emperor`; `IsEmperorEnabled`), and 8-cut counters played out of turn:
  4-stop (twice as many 4s as the 8s; `IsFourStopEnabled`), 10-return (tens of the same suits as the 8s; `IsTenReturnEnabled`) and 7-counter (♦7 cancels the 8-cut; `IsSevenCounterEnabled`),
  chosen via `CounterEightCut()` while `PendingChoice` is set, and 10-seal (after a 10, the strongest rank and jokers can't be
  played until the field clears; `IsTenSealEnabled`, state in `DaifugoGame.IsTenSealed`), and 6-barrier (after a 6, plays have no special card effects until the
  field clears; `IsSixBarrierEnabled`, state in `DaifugoGame.IsSixBarrier`), color lock (`IsColorLockEnabled`), uprising
  (the previous Daihinmin can start a revolution with 3+ of a rank; `IsUprisingEnabled`), lucky seven (exactly three 7s discard the rest
  of the hand and finish; `IsLuckySevenEnabled`), assassination (a group of the weakest rank beats a group of the strongest rank;
  `IsAssassinationEnabled`), Q unlock (a Q releases suit, color and number locks; `IsQueenUnlockEnabled`), joker claim (a 4 takes the
  next player's jokers; `IsJokerClaimEnabled`), A rotation (everyone passes random cards to the next player; `IsAceRotationEnabled`),
  K pickup (the others take random cards from the discards; `IsKingPickupEnabled`) and 4-blast (taking a trick with 4s makes the player
  discard chosen cards via `BlastCards()`; `IsFourBlastEnabled`). Other special rules are not supported yet.
- Other optional variations: Daifugo leeway (the previous Daifugo must pass on their first turn; `IsDaifugoLeewayEnabled`) and
  card-count ranking (the game ends at the first finish and the others are ranked by the cards left; `IsCardCountRankingEnabled`).
- The cards that trigger special rules are settings, separate from the on/off flags: `EightCutRanks`, `ElevenBackRanks`,
  `SandstormRanks`, `AmbulanceRanks`, `CataclysmRanks`, `SpadeThreeReturnCards`, `StartCard`, etc. (defaults follow the
  rule names, e.g. 8 for 8-cut and ♠3 for spade-3 return).
- Pending choices (7-pass, 9-return, 9-demand, K pass-around, 10-discard, Q-bomber, 4-blast, 8-cut counters) can be resolved generically: `IDaifugoCpuStrategy.ChoosePendingChoice()`
  returns a `DaifugoChoiceAnswer` that `DaifugoGame.ResolveChoice()` accepts. New choice kinds will not add interface methods.
- Exchange card counts are rule settings (`DaifugoExchangeCardCount` / `FugoExchangeCardCount`, 0 disables).
- The deck and deal are configurable: pass any card list with `With(deck: ...)` (duplicates allowed, e.g. two decks or extra
  jokers), `possibleCards:` for what players may assume exists (cards removed face-down stay hidden from the CPU), and
  `handCardCount:` to deal a fixed number of cards each. `DeckExtensions` (`Repeat` / `AddCards` / `RemoveCards` /
  `RemoveRandom`) helps build such decks.
- Everything except the presentation belongs to the library: rules, rule-related calculations, and the CPU with its
  strength levels (`DaifugoCpuLevel`). The caller decides how to use, configure and present them; `ToString()` returns
  language-neutral debug strings, and display text is left to the caller.
- `DaifugoGame.History` records every action result in order (the player view hides cards passed by 7-pass from
  uninvolved players), and `Clone()` copies the whole game state for look-ahead or undo (the undo stack itself is left
  to the caller). `DaifugoRuleSettings` implements value equality.
- `FindPlays()` returns every way to read the selected cards (e.g. which end a joker fills in a run) so a player can choose.
- Code comments are in Japanese. Tests use NUnit; the test assembly must be named `Zizo.Daifugo.Tests`.

[MIT License](LICENSE)
