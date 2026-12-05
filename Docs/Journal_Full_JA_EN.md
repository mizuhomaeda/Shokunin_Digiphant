# Shokunin Digiphant 制作ジャーナル

DES INV 202 / DesComp Project 2
2026年11月24日 — 12月3日

---

## このゲームについて

3人で1頭の象を動かす、協力型の寿司屋ゲームです。3人がウェブカメラの前に横に並び、それぞれの体の動きが1頭の象の別々の部分を動かします。P1は指を曲げてタイミングのゲージを止め、P2は開いた手でネズミを払い、P3は小道具を手に持って見せます。3人のうち誰か1人が動かないと、象は寿司を作れません。

5つのステージがあり、ステージが上がるごとに出さなければならないお皿が1枚増えます。ミシュランの星が5つあり、ネズミが食べ物に届くたびに1つ減ります。星がなくなると店は閉まります。

Unityで作り、体の認識はMediaPipeをPythonで動かしてUnityに送っています。私の担当は内装、画面表示、チュートリアル、そしてルールです。体の動きの認識は他の2人の担当です。

---

## 1. 土台づくり

11月24日から30日です。

最初にやったのは、まな板の上で遊べるルールを紙の上で決めることでした。コードを書く前に、寿司が1個できるまでに何工程あるのか、どの工程で誰が何をするのかを決めてしまいました。工程は3つにしました。切る、わさびを乗せて刺身を乗せる、下駄に盛る、です。

ルールをコードにするとき、ルールだけが入ったファイルを1つ作って、他の全部のファイルがそこに問い合わせる形にしました。見た目のファイルがルールを自分で持ってしまうと、同じことを2か所で決めることになり、片方を直しても片方が古いままになります。それを避けたかったので、ルールは1か所にしかない形にしました。

厨房のステージ、コック帽、象の横移動を作りました。厨房は手で配置するのではなく、メニューコマンドから組み立てる形にしました。シーンのファイルはチームでマージすると必ず壊れるので、gitに入れないことにしたためです。配置を変えたいときは、コマンドの中身を書き換えます。

チームで使う tracking bridge を自分たちの形に直して共有し、チーム用のドキュメントも書きました。

## 2. 画面と食べ物

12月1日です。

画面の表示を UI Toolkit で作り直しました。最初は画面の上にそのまま文字を描いていましたが、離れたところから読めず、レイアウトも組めませんでした。

食べ物に見た目をつけました。包丁は板ではなく本物の刃の形にして、まぐろの色を濃くしました。

お皿が出たお祝いの演出の間は、ネズミが動かないようにしました。お祝いの最中にネズミに星を取られると、何が起きたのか分からなくなるためです。

下駄の上にある寿司を、象が1周して戻ってきても消えないようにしました。1周ごとにリセットされると、お皿を完成させることができません。

他の2人のウェブカメラの手の認識をマージしました。

STARTを押すまでタイトル画面で待つようにしました。3人がカメラの前の自分の位置に着くまで、時計が進んでしまうためです。同じ画面に motion check を足しました。カメラが本当にその動きを見たかどうかが、プレイヤー自身の目で確認できる表示です。

店の音を入れました。

P2の、開いた手で鼻を振る動きが届かない問題を調べて、文書に残しました。動きの途中で開いた手の判定が外れてしまい、動きの履歴が空になるためです。自分で直せる場所ではなかったので、原因だけ書いて渡しました。

## 3. ルールを煮詰める

12月2日です。この日はルールの詰めと見た目の調整を一日かけてやりました。

シャリ1つにつき挑戦は1回だけにして、順番通りに進むようにしました。好きなシャリを選べる形にしていたのですが、わさびは決まった1つのシャリに乗るので、刺身が別のシャリに乗れるとわさびの乗っていない寿司ができてしまいます。わさびの工程そのものが意味を失うので、1つずつ順番にしました。

今どのシャリを使っているのかに印をつけて、落下の判定をそのシャリに対して行うようにしました。印は最初ランプでしたが、実際の矢印に変えました。ランプだと「光っている」ことしか伝わらず、どこに落とせばいいのかが伝わりませんでした。下駄も同じ狙い方にそろえました。

失敗して駄目になった寿司が、下駄の次に置くべき場所に残らないようにしました。次に狙えと言われている場所に邪魔なものがあることになるためです。駄目になったものは下駄の手前の、何もない台の上に散らばります。

象が自分で移動するようにして、NEXTボタンをなくしました。ボタンを押して進む形は、3人がカメラの前に立っている状況に合いませんでした。

象が動き出す直前に DONE と出すようにしました。何も言わずに動き出すと、自分の操作で動いたのか分からないためです。

## 4. 見た目と読みやすさ

同じ12月2日です。

照明を落としました。最初は画像そのものを暗く処理していたのですが、部屋そのものを暗くする形に変えました。画像を暗くすると全部が均等に沈んで、どこを見ればいいのか分からなくなります。

カメラを奥の壁寄りに動かして、上向きに傾けました。天井のフレームは外しました。カウンターの白が飛んで真っ白になっていたので、露出を抑えました。

ステーションの矢印を大きくして、数字をそれぞれ自分のラベルと対応させました。暗いパネルが何種類もあったので1つに統一しました。星は見える位置に移して、立たせました。わさびは見える形にしました。

表示から「geta」という単語をなくしました。英語の文の中に突然ローマ字で出てきても、何のことか伝わらないためです。

完成した寿司を運び去るとき、紙を画面を横切って飛ばす演出にしました。

全体を、離れた場所から読める大きさに直しました。3人が立ってプレイするゲームなので、座って画面を見る距離では判断できません。

## 5. 3人への説明

同じ12月2日です。

スタート画面と結果画面を作り直しました。motion check は最初、画面の右側に7行の縦のリストでした。これだと自分の名前を2か所で読まないと、自分の動きがどうなっているか分からなくなります。プレイヤーごとに自分のパネルを持つ形に変えて、「カメラが見たか」の答えをそのパネルの中に入れました。

3つの動きの説明は、何度も形を変えました。最初はコードで絵を描き、次に画像にして、最後は言葉で書く形にしました。小さく表示すると、絵は何を表しているのか分からなくなります。

テストパネルのボタンが自分で切れてしまう問題を直し、キーボードのテストキーを1枚のカードにまとめました。3人が揃わないと動きの確認ができないので、キーボードで全部の工程を試せるようにしてあります。

## 6. チームの入力が揃う

12月3日です。この日に3人分の体の動きが全部入りました。

メンバー1がP1の指を曲げる動きを入れたのでマージし、P1のパネルに載せました。P2の開いた手でネズミを払う動きもマージしました。その後、メンバー1がカメラの画面をP1とP2のゾーンに分け、さらに3人ゾーンに対応させ、カメラを自動起動にしました。P2の色は青になりました。

メンバー2がP3の小道具カメラと、象が椅子に登る動きを入れました。props.py はPlayを押すと自動で立ち上がります。その後、小道具のモデルを学習しなおして、判定のしきい値を0.7から0.6に下げました。前より小道具を認識しやすくなっています。

P1の動きが拍手から指を曲げる動きに変わったので、名前を直しました。タイトル画面の説明、ゲーム中のメーターのキャプション、結果画面の全部です。ゲーム中のキャプションだけは、レイアウトのファイルを直しても画面に残りました。キャプションは毎フレームコード側で書き直されていて、レイアウトの文字を上書きしていました。

ニュートラルポーズの10秒のカウントダウンを画面に出しました。何秒キープすればいいのか分からないためです。最初はボタンの中に入れたのですが、ボタンの大きさに合わせると小さすぎて、プレイヤーが立っている位置から読めませんでした。ボタンの横に、カウンターの数字と同じ大きさで出す形にしました。

カメラのプレビューをミシュランの星の下に移動させました。常時表示したままプレイする可能性があり、元の位置ではお皿の数と制限時間に重なっていたためです。

## 7. 仕上げ

同じ12月3日です。

失敗したときに刺身や寿司が散らばるエフェクトを戻しました。在庫が減って挑戦できなくなる形は一旦やめて、無限に挑戦できるまま、散らばる絵だけを残しました。

結果画面の FISH YOU WASTED と GERMS がずっとゼロのままでした。無限に挑戦できる形にしたとき、緑の外を押しても「失敗した」がルールに伝わらなくなっていたためです。数えるだけの処理をルールに足して、在庫は減らさず、挑戦の回数も変えずに、数字だけが増えるようにしました。ルールバージョンを10に上げて、日本語と英語のルール文書にも同じ番号を書きました。

メンバー2の3つの新しいコンポーネントを、シーンを組み立てるメニューコマンドに登録しました。登録されていなかったので、コマンドから組み立てた人のシーンにはP3の入力が入らない状態でした。

## 8. つまずいたこととその原因

**マージで自分の見た目が消えた。** メンバーの変更を取り込んだとき、自分が書いたタイミングバーの装飾のルールが落ちていました。

**直したはずの文字が画面に残った。** メーターのキャプションは毎フレームコード側で書き直されていて、レイアウトのファイルを直しても上書きされていました。画面に出ている文字がどこで決まっているのかは、レイアウトだけ見ても分かりません。

**タイトル画面がまるごと出なくなった。** 画面の部品を探す処理が、部品が全部揃っているかを確かめる処理より後ろにありました。確かめる時点ではまだ見つかっていない扱いになり、表示そのものが中止されていました。

**結果画面の数字が2つ、ずっとゼロだった。** 無限に挑戦できる形にしたとき、失敗がルールに伝わらなくなっていました。絵は出ているので、画面を見ているだけでは気づけませんでした。

**メンバーの画面で、象側の奥半分だけ暗かった。** 厨房の照明はシーンのファイルに保存されず、メニューコマンドで作られます。照明を足したあとは、各自がコマンドを再実行する必要がありました。

**メンバーの新しいファイルを入れるとコンパイルが通らない。** プロジェクトのファイル一覧にも手で足す必要があります。この一覧はgitに入れていないので、pullだけでは揃いません。

**bridge.py が古いまま動く。** 同じファイルが2か所にあり、pullのあと毎回コピーする必要があります。

**カメラが突然止まる。** 映像が届かなくなると bridge.py は自分で終わる作りになっています。`Camera stopped delivering frames.` というエラーが出ていました。

**gitで事故る種類のコミットがあった。** シーンのファイルを間違ってコミットすると、他のメンバーが丸1日を失います。気をつけるのではなく、git自体にその種類のコミットを拒否させる仕組みを入れました。

---

# Shokunin Digiphant Design Journal

DES INV 202 / DesComp Project 2
November 24 to December 3, 2026

---

## About the game

Shokunin Digiphant is a co-op sushi game for three players who drive one elephant. The three of us stand side by side in front of a webcam, and each person's body moves a different part of the same elephant. P1 curls their fingers to stop a timing bar. P2 swats mice away with an open hand. P3 holds up props. If one of the three does nothing, the elephant cannot make sushi.

There are five stages, and each stage asks for one more plate than the last. The shop has five Michelin stars, and one star comes off every time a mouse reaches the food. When the stars run out, the shop closes.

We built it in Unity. The body tracking runs in Python with MediaPipe and sends values to Unity. My part is the interior, the on-screen display, the tutorial, and the rules. The other two members own the body tracking.

---

## 1. Building the base

November 24 to 30.

The first thing I did was decide the rules on paper, on the cutting board, before writing any code. I decided how many steps it takes to finish one piece of sushi, and who does what in each step. I settled on three steps: cut the fish, put wasabi on the rice and the fish on top, and plate it on the geta.

When I turned the rules into code, I made one file that holds only the rules, and every other file asks that file. If a display file keeps its own copy of a rule, then the same thing is decided in two places, and fixing one leaves the other one old. I wanted to avoid that, so there is only one place where a rule lives.

I built the kitchen stage, the chef hat, and the elephant's sideways movement. The kitchen is not placed by hand. It is built from a menu command, because a Unity scene file always breaks when a team merges it, so we decided not to put it in git. When I want to change the layout, I change the command instead.

I also reworked the tracking bridge for our team and shared it, and wrote the team documents.

## 2. The display and the food

December 1.

I rebuilt the display in UI Toolkit. At first I drew text straight onto the screen, but it was not readable from a distance and I could not lay anything out.

I gave the food a real look. The knife became an actual blade instead of a flat board, and I made the tuna a deeper color.

I stopped the mice while a plate is being celebrated. If a mouse takes a star in the middle of the celebration, the player cannot tell what just happened.

I made the sushi on the geta stay there when the elephant comes back around. If it reset every lap, no plate could ever be finished.

I merged the other members' webcam hand tracking.

I made the game wait on a title screen until somebody presses START, because the clock was eating the round while three people were still finding their places in front of the camera. On the same screen I added a motion check, which is a display that lets the players see with their own eyes whether the camera really saw their move.

I added the sound of the shop.

I looked into why P2's open-hand trunk sweep never fires, and wrote it down. The open hand test fails partway through the sweep, which empties the history the motion test needs. It was not in a file I own, so I wrote down the cause and handed it over.

## 3. Settling the rules

December 2. I spent this whole day on the rules and on how things look.

I made each bed of rice take one attempt, in order. I had let the players use any free bed, but the wasabi goes on one named bed, so if the fish could land on a different one, the result would be a piece with no wasabi on it. That makes the wasabi step meaningless, so the beds go one at a time now.

I marked which bed is in play and judged the drop against that bed. The marker started as a lamp, and I changed it to an actual arrow. A lamp only says "this one is lit." It does not say where to let the fish go. I aimed the geta the same way.

I kept ruined pieces off the spot the players are next told to aim at. Otherwise the place the arrow points at already has something in the way of it. Ruined food scatters on the bare counter in front of the board instead.

I let the elephant move itself and took the NEXT button away. Pressing a button to move on did not fit three people standing in front of a camera.

I made the game say DONE in the beat before the elephant moves. Without it, the elephant just starts walking and the players cannot tell whether they caused it.

## 4. Making it readable

Still December 2.

I turned the lights down. At first I darkened the rendered image, and I changed it to make the room itself dark. Darkening the image sinks everything evenly, so there is nothing left to look at first.

I moved the camera in toward the back wall and tilted it up, and dropped the ceiling frame. The white counter was blowing out to pure white, so I brought the exposure down.

I grew the station arrows and tied each number to its own label. There were several kinds of dark panel, so I cut it down to one. I moved the stars where they can be seen and stood them up. I made the wasabi actually show.

I took the word "geta" out of the display. In the middle of an English sentence it does not tell anybody anything.

When a finished piece is carried away, a sheet of paper now flies across the screen.

Then I went over everything again at a size that reads from across a room. Three people play this standing up, so a size that works at desk distance does not work here.

## 5. Explaining it to three people

Still December 2.

I rebuilt the start screen and the results screen. The motion check used to be a column of seven lines down the right side of the screen. That meant reading your own name in two places to find out about one of your own moves. I gave each player their own panel and put the answer to "did the camera see that" inside that panel.

I changed the three move explanations several times. First I drew them in code, then as pictures, and in the end I wrote them in words. At a small size, a drawing stops saying what it is.

I fixed the test panel cutting off its own buttons, and put the keyboard test keys on one card. Three people are not always in the room, so every step can be tried from the keyboard.

## 6. The team's inputs land

December 3. All three players' body inputs came in on this day.

Member 1 added P1's finger curl, so I merged it and put it on P1's own panel. I also merged P2's open-hand swat. After that, member 1 split the camera view into a P1 zone and a P2 zone, then supported three zones and made the camera start on its own. P2's color became blue.

Member 2 added P3's prop camera and the elephant climbing onto a chair. props.py starts by itself when Play is pressed. After that they retrained the prop model and lowered the confidence threshold from 0.7 to 0.6, which makes a prop easier to recognize than before.

P1's move changed from a clap to a finger curl, so I fixed the name everywhere: the title screen, the meter caption during play, and the results screen. The caption during play stayed on screen even after I fixed the layout file. The caption is written again every frame from code, which was overriding the layout.

I put the ten second countdown for the neutral pose on screen, because there was no way to tell how long to hold the pose. I first put the number inside the button, but at button size it was too small to read from where the players stand. It sits beside the button now, at the size of a number on the counter.

I moved the camera preview under the Michelin stars. It may be left on for the whole round, and where it was it covered the plate count and the time limit.

## 7. Finishing

Still December 3.

I brought back the effect of ruined sashimi and sushi scattering on a failure. I left the stock system alone for now, so the players still get unlimited tries, and only the scattering came back.

FISH YOU WASTED and GERMS on the results screen had been stuck at zero. When I made the tries unlimited, a press outside the green band stopped telling the rules that anything had gone wrong. I added a counting-only path to the rules, so the tally moves while the stock and the number of tries stay exactly as they were. I raised the rules version to 10 and wrote the same number into both the Japanese and the English rules documents.

I registered member 2's three new components in the menu command that builds the scene. They were not registered, so anybody who built the scene from the command got no P3 input at all.

## 8. What went wrong, and why

**A merge dropped my own styling.** When I pulled a member's changes in, the styling rules I had written for the timing bar were gone.

**Text I had already fixed was still on screen.** The meter caption is written again every frame from code, so fixing the layout file changed nothing. Looking at the layout alone does not tell you where a piece of on-screen text is decided.

**The whole title screen stopped appearing.** The code that finds the screen's parts ran after the code that checks whether all the parts are there. At the moment of the check one part counted as not found, so the display was cancelled.

**Two numbers on the results screen were stuck at zero.** When I made the tries unlimited, failures stopped reaching the rules. The scattering still showed, so watching the screen was never going to catch it.

**On a member's machine, the far half on the elephant's side was dark.** The kitchen lights are not saved in the scene file. They are created by the menu command, so after lights are added, everybody has to run that command again.

**A member's new file stops the project from compiling.** New files also have to be added to the project's file list by hand, and that list is not in git, so pulling is not enough.

**bridge.py keeps running as the old version.** The same file lives in two places, and it has to be copied again after every pull.

**The camera stops out of nowhere.** bridge.py ends itself when frames stop arriving. The error was `Camera stopped delivering frames.`

**Some git commits cost the team a day.** Committing the scene file by mistake loses another member a whole day. Instead of being careful, I made git itself refuse that kind of commit.
