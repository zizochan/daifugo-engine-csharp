# Changelog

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
