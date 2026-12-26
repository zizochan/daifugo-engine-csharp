# Changelog

## [1.1.0] - 2026-12-26

### 既定の動きの変更

- 既定のジョーカーの枚数（`Deck.DefaultJokerCount`）を 1 枚から 2 枚に変えました。`With(deck: Deck.Create(jokerCount: 1))` で今までと同じ山札になります。
- 山札の枚数が人数で割り切れない時、余る枚数のカードを配る前にランダムに抜き、全員の手札を同じ枚数にするようにしました
  （ジョーカーは抜きません）。`With(isEvenDealEnabled: false)` で、今までどおり全て配ります。抜く枚数は `EvenDealRemovedCardCount` で読めます。
- カード交換で、大富豪・富豪が、元の手札から渡すカードを選んだ後に、同時に交換するようにしました
  （選ぶ時は、何を受け取るかが分かりません。`ExchangeRecords` には `GiveExchangeCards()` を呼んだ時に入ります）。
  `With(isExchangeReceiveFirstEnabled: true)` で、今までどおり先に受け取ってから選びます。
- `DaifugoActionEvent` に値を追加し、途中にも入れたため、既存の値の数値が変わりました。数値で保存している場合は、名前で保存してください。

### 追加したルール（どれも既定はなしです）

- 4 止め・7 カウンター・10 返し（`IsFourStopEnabled` / `IsSevenCounterEnabled` / `IsTenReturnEnabled`）を追加しました。誰かが 8 切りをした時、手番に関係なく、
  出た 8 の枚数の 2 倍の 4（4 止め）、♦7（7 カウンター）、出た 8 と同じスート・同じ枚数の 10（10 返し）を出せます。
  4 止め・10 返しは出したプレイヤーが場を流してそこから再開し、7 カウンターは 8 切りを取り消します。返せるプレイヤーは 1 人ずつ
  `DaifugoChoiceKind.EightCutCounter` で選びます（`DaifugoGame.CounterEightCut()` / `GetEightCutCounters()`、`DaifugoChoiceAnswer.Pass()`、
  `DaifugoRules.GetEightCutCounters()` / `FindEightCutCounter()`、`DaifugoActionEvent.EightCutCounterChance` / `FourStop` / `SevenCounter` / `TenReturn`）。
  数字・カードは `FourStopRanks` / `SevenCounterCards` / `TenReturnRanks` で変えられます。
- 9 戻し（`IsNineReturnEnabled`、数字は `NineReturnRanks`）を追加しました。9 を含む手を出すと、9 の枚数だけ選んだカードを前のプレイヤーに渡します
  （7 渡しの逆向き。`DaifugoChoiceKind.ReturnCards` / `DaifugoGame.ReturnCards()` / `DaifugoActionEvent.NineReturn`）。
- 9 もらい（`IsNineDemandEnabled`、数字は `NineDemandRanks`）を追加しました。9 を含む手を出すと、相手と数字（またはジョーカー）を 1 つ選び、
  相手はその数字のカードを全て渡します（`DaifugoChoiceKind.DemandCards` / `DaifugoGame.DemandCards()` / `DaifugoChoiceAnswer.FromDemand()` /
  `DaifugoActionResult.DemandRecord` / `DaifugoActionEvent.NineDemand`。相手に選べるプレイヤーは `DaifugoGame.GetDemandTargets()`）。
- K 牧師（`IsPassAroundEnabled`、数字は `PassAroundRanks`）を追加しました。K を含む手を出すと、まだ上がっていない全員が K の枚数だけ選んだカードを、
  同時に次のプレイヤーに渡します（全員が 1 人ずつ `DaifugoChoiceKind.PassAroundCards` / `DaifugoGame.PassAroundCards()` で選び、最後に `DaifugoActionEvent.CardsPassedAround` で渡す）。
- A 回し（`IsAceRotationEnabled`、数字は `AceRotationRanks`）を追加しました。A を含む手を出すと、まだ上がっていない全員が、A の枚数だけランダムに選んだカードを
  同時に次のプレイヤーに渡します（`DaifugoActionEvent.AceRotation`、渡したカードは `DaifugoActionResult.RotatedCards`）。
- K 拾い（`IsKingPickupEnabled`、数字は `KingPickupRanks`）を追加しました。K を含む手を出すと、出したプレイヤー以外が、K の枚数だけ捨て札（場に出たカードのうち、
  今の場にないもの）からランダムにカードを取ります（`DaifugoActionEvent.KingPickup`、取ったカードは `DaifugoActionResult.PickedCards`。場にあるカードは `DaifugoField.Cards`）。
- ジョーカー請求（`IsJokerClaimEnabled`、数字は `JokerClaimRanks`）を追加しました。4 を含む手を出すと、次のプレイヤーは持っているジョーカーを、4 の枚数まで
  出したプレイヤーに渡します（`DaifugoActionEvent.JokerClaim`、渡したジョーカーは `DaifugoActionResult.JokerClaimRecord`）。
- 4 爆破（`IsFourBlastEnabled`、数字は `FourBlastRanks`）を追加しました。4 を含む手で場を取ると、次に出す前に、4 の枚数だけ選んだカードを捨てます
  （`DaifugoChoiceKind.BlastCards` / `DaifugoGame.BlastCards()` / `DaifugoActionEvent.FourBlast`。場が流れた後に選ぶので、`Pass()` の結果でも待つことがあります）。
- 10 封じ（`IsTenSealEnabled`）を追加しました。10 を含む手を出すと、場が流れるまで、一番強い数字（強さが逆の時は一番弱い数字）とジョーカーを
  含む手を出せません。今の状態は `DaifugoGame.IsTenSealed` / `DaifugoPlayContext.IsTenSealed`、起きたことは `DaifugoActionEvent.TenSealStarted` で読めます。
  起きる数字は `TenSealRanks` で変えられます。
- 6 バリア（`IsSixBarrierEnabled`）を追加しました。6 を含む手を出すと、場が流れるまで、その後に出した手の特殊カードの効果（8 切り・革命・11 バックなど）が
  起きません（縛り・数字縛りは起きます）。その間は、どのカードで上がっても反則になりません。今の状態は `DaifugoGame.IsSixBarrier` /
  `DaifugoPlayContext.IsSixBarrier`、起きたことは `DaifugoActionEvent.SixBarrierStarted` で読めます。起きる数字は `SixBarrierRanks` で変えられます。
- 一揆（`IsUprisingEnabled`）を追加しました。前のゲームの大貧民は、同じ数字の 3 枚以上で革命を起こせます（革命が無効でも使えます。
  `DaifugoActionEvent.Uprising`、判定は `DaifugoRules.CausesUprising()`）。
- ラッキーセブン（`IsLuckySevenEnabled`、数字は `LuckySevenRanks`）を追加しました。7 をちょうど 3 枚出すと、残りの手札を全て捨てて上がります
  （`DaifugoActionEvent.LuckySeven`、捨てたカードは `DaifugoActionResult.DiscardedHandCards`、判定は `DaifugoRules.CausesLuckySeven()`）。
- 暗殺（`IsAssassinationEnabled`）を追加しました。一番強い数字の組の上に、一番弱い数字の同じ枚数の組を出せます
  （強さが逆の時は逆。`DaifugoActionEvent.Assassination`、判定は `DaifugoRules.CausesAssassination()`）。
- Q 解き（`IsQueenUnlockEnabled`、数字は `QueenUnlockRanks`）を追加しました。縛り（スート・色・数字）がある時に Q を含む手を出すと、出した後は縛りがなくなります
  （`DaifugoActionEvent.QueenUnlock`、判定は `DaifugoRules.CausesQueenUnlock()`）。
- 色縛り（`IsColorLockEnabled`）を追加しました。同じ色（♠♣ が黒、♥♦ が赤）の組み合わせの手が続くと、場が流れるまでその色の組み合わせの手しか出せません
  （`CardColor`、`DaifugoRules.GetColor()`、縛られた色は `DaifugoGame.LockedColors` / `DaifugoPlayContext.LockedColors` / `DaifugoPlayerView.LockedColors`、
  起きたことは `DaifugoActionEvent.ColorLockStarted`）。
- 差の数字縛り（`IsStepNumberLockEnabled`）を追加しました。2 つ強い数字が続くと、場が流れるまで 2 つずつ強い数字しか出せません
  （差は `StepNumberLockSteps` で変えられ、複数指定もできます）。今の縛りの差は `LockedRankStep` で読めます。
- パス禁止（`IsForcedPlayEnabled`）を追加しました。出せる手がある時はパスできません（出せる手が全て反則上がりになる時だけはパスできます）。
- 大富豪の余裕（`IsDaifugoLeewayEnabled`）を追加しました。2 ゲーム目以降、前のゲームの大富豪は、最初の手番で必ずパスします
  （`DaifugoGame.IsPassRequired()`、`DaifugoActionEvent.DaifugoLeeway`）。
- 残り枚数で順位（`IsCardCountRankingEnabled`）を追加しました。誰かが上がった時点でゲームが終わり、残りのプレイヤーは手札の枚数が少ない順に順位が付きます
  （同じなら、残りのカードが弱い方が上。`DaifugoActionEvent.CardCountRanking`）。
- 手札の回し渡し（`IsHandRotationEnabled`）を追加しました。場が流れるたびに、全員がランダムに選んだ 1 枚を次のプレイヤーに渡します。
  渡したカードは `DaifugoActionResult.RotatedCards`、起きたことは `DaifugoActionEvent.HandsRotated` で読めます。
- 偶奇場（`IsParityFieldEnabled`）を追加しました。奇数しか出せない場と偶数しか出せない場が、場が流れるたびに入れ替わります。
  今の場は `DaifugoGame.FieldParity` で読めます。場が空の時に出せる手がなければ、パスできます。
- 勝手に革命（`RandomRevolutionStepPercent`）を追加しました。カードを出した時に、出したカードに関係なく、ランダムに革命が起きます。
  確率は 0% から始まり、手番が進むたびに決めた値だけ上がって、起きたら 0% に戻ります（今の確率は `DaifugoGame.RandomRevolutionPercent`）。
  起きたことは `DaifugoActionEvent.RandomRevolution` で読めます。
- 逆のカード交換（`IsReverseExchangeEnabled`）を追加しました。大富豪・富豪が一番強いカードを渡し、大貧民・貧民が渡すカードを選びます。

### 変更したルール

- スペ 3 返しを、ジョーカー 2 枚以上の手にも使えるようにしました。場がジョーカーだけの手の時に、スペ 3 返しのカード
  （`SpadeThreeReturnCards`）を同じ枚数出せば返せます。普通の山札（♠3 が 1 枚）では今までと同じ動きです。
  `SpadeThreeReturnCards` に同じ数字のカードを複数指定している場合（♠3・♣3 など）は、それらのペアでジョーカー 2 枚を返せるようになります。
- 片縛り（`IsPartialSuitLockEnabled`）を、縛り（`IsSuitLockEnabled`）が無効でも使えるようにしました（縛りの動きも含みます）。
- 階段革命（`IsStairsRevolutionEnabled`）を、革命（`IsRevolutionEnabled`）が無効でも使えるようにしました。

### 追加した機能

- カードを出す場を複数にできる `FieldCount` を追加しました（既定は 1 で、今までと同じ動きです）。`With(fieldCount: 2)` にすると、
  手番ごとに好きな場を選んで出せます。場ごとの状態は `DaifugoGame.Fields`（`DaifugoField`）、流れた場は `DaifugoActionResult.ClearedFields` で読めます。
  CPU の手は `DaifugoCpuStrategy.ChooseMove()` で選びます（`DaifugoPlayerView.CreateForAllFields()`）。
- 途中で抜ける（リタイアする）`DaifugoGame.Retire()` を追加しました。手札を残したまま抜けて、ゲームが終わると最下位側の順位になります
  （時間切れや切断などに使えます）。リタイアしたプレイヤーは `RetiredPlayers`、起きたことは `DaifugoActionEvent.PlayerRetired` で読めます。
- プレイヤーごとに必ず配るカードを決める `FixedDealCards` を追加しました
  （例: `With(fixedDealCards: new[] { new Card[0], new[] { Card.Joker } })` で、プレイヤー 1 に必ずジョーカーを 1 枚配ります）。
  `DaifugoPlayerView.Settings` では、他のプレイヤーの手札が分からないように空になります。
- カード交換で渡せないカードを決める `UnexchangeableCards` と、手札のうち渡せるカードを調べる `DaifugoRules.GetExchangeableCards()` を追加しました。
- 2 ゲーム目以降の最初の手番を、1 ゲーム目の決め方にかかわらずランダムにする `DaifugoNextGameStart.Random` を追加しました。
- 効果を起こすのに 1 回の手でそろえる枚数を返す `DaifugoRules.GetRequiredCardCount()` を追加しました（砂嵐・ラッキーセブンは 3 枚、救急車は 2 枚など）。
- 途中の局面で手札を差し替える `DaifugoGame.SetHand()` を追加しました（テスト・デバッグ用）。
- 手番を変える `DaifugoGame.SetCurrentPlayer()` を追加しました（テスト・デバッグ用）。

### CPU

- ヒント向けに、人の目から見て自然な手（ペアを崩さない、ジョーカーで補わない、縛れる方を出す、弱い方を出す）を先頭にした順を返す
  `DaifugoCpuStrategy.EvaluateNaturalMoves()` を追加しました。
- 種類ごとに選ぶメソッド `DaifugoCpuStrategy.ChooseDemand()`（9 もらい）/ `ChooseEightCutCounter()`（4 止め・10 返し・7 カウンター）を追加しました。
- `DaifugoCpuLevel.Normal` が、親の時に一番強いカード（一番強い数字・ジョーカー）を含む手を、一番良い手でない限り選ばないようにしました（初手から 2 を出すことがあったため）。
- CPU が勝ち切れる時に、上がるまでの手数が一番少ない手を選ぶようにしました（例: 8 切りありで手札が 8・8・9 なら、8 をペアで出します）。
- CPU が、スート縛りを狙って強いカードを早く使いすぎないようにしました（縛りになる手を優先するのは、1〜2 段階強いくらいまでの時だけです）。
- CPU が、ジョーカーを早いうちに単体や穴埋めで使わないようにしました。
- パス禁止でパスできない時、CPU は弱い手を優先して出すようにしました（強いカードを温存します）。
- CPU が、7 渡し・9 戻し・10 捨て・Q ボンバー・カード交換で、残りの手札が禁止のカードだけになる選び方を（他に選び方があれば）しないようにしました。
- A 回し・K 拾い・ジョーカー請求・勝手に革命・残り枚数で順位は、CPU は起きることを考えずに手を選びます。

## [1.0.0] - 2026-12-16

- 初回リリース。トランプゲーム「大富豪（大貧民）」のルール処理と CPU 思考を行う、汎用的な C# ライブラリを公開しました。
  - カード・山札の管理、出し方の判定（1 枚出し・同じ数字の複数枚出し・階段、ジョーカー）、出せる手の列挙
  - 手番・パス・場流し・上がりの進行、順位と身分、ゲーム間のカード交換
  - 特殊ルール（8 切り、革命、階段革命、縛り、11 バック、6 戻し、スペ 3 返し、都落ち、禁止上がり など）とローカルルール
    （5 スキップ、7 渡し、9 リバース、10 捨て、Q ボンバー、数字縛り、下剋上、砂嵐、救急車、天変地異、エンペラー）
  - 選んだカードの出し方（ジョーカーの補い方）を全て返す `FindPlays()`。プレイヤーにジョーカーの使い方を選ばせられる
  - 強さを選べる CPU（`DaifugoCpuStrategy`）と、手のスコア（`EvaluateMoves()`）
  - 操作の履歴（`DaifugoGame.History` / `DaifugoPlayerView.History`）、ゲームの複製（`DaifugoGame.Clone()`）、ルール設定の比較（`Equals()`）
  - カード交換の枚数の設定（`DaifugoRuleSettings.DaifugoExchangeCardCount` / `FugoExchangeCardCount`）
  - カードを出した後に選ぶこと（7 渡し・10 捨て・Q ボンバー）を、種類によらず扱える `ChoosePendingChoice()` / `ResolveChoice()`
  - 山札と配る枚数の設定（`DaifugoRuleSettings.DeckCards` / `PossibleCards` / `HandCardCount`）。2 デックを混ぜる、ジョーカーを増やす、
    数字を絞る、山札から伏せて抜く、少ない手札で遊ぶ、などを利用側で組み立てられる
  - 山札を作るための関数（`DeckExtensions`: `Repeat` / `AddCards` / `RemoveCards` / `RemoveRandom`）
  - 特殊カードの効果が起きる数字・カードの設定（`DaifugoRuleSettings.EightCutRanks` / `ElevenBackRanks` / `SandstormRanks` /
    `SpadeThreeReturnCards` / `StartCard` など）。4 切りにする、4・7・J のどれでも 11 バックにする、♥5 でジョーカーを返す、などができる
