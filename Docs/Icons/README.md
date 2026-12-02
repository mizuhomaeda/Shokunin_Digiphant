# The pictograms on the start screen

Six flat pictures, drawn as SVG here and exported to PNG in
`Assets/StudentWork/UI/Icons/`, which is what the stylesheet points at.

The three food pictures are solid shapes in the game's own colours, because
food is a thing. The three move pictures are line drawings, because a move is
something somebody does, and they are built on Phosphor Icons rather than
drawn by hand: a hand drawn from scratch at this size comes out as a smudge.

| picture | made from |
| --- | --- |
| step-cut | drawn here |
| step-nigiri | drawn here |
| step-plate | drawn here |
| move-clap | Phosphor `hands-clapping` |
| move-sweep | Phosphor `hand-palm` and `arrow-right` |
| move-prop | Phosphor `hand-palm` and `knife`, on a card drawn here |

Phosphor Icons is MIT licensed and the licence is in `phosphor/LICENSE`. The
icon files it was built from are in `phosphor/` so the pictures can be made
again without a network connection.

To change one, edit its SVG and run:

    qlmanage -t -s 560 -o . NAME.svg
    sips -c 320 560 NAME.svg.png --out NAME.png

Every SVG is a 280 by 280 square with the art inside a 280 by 160 band in the
middle of it, which is what the crop in the second command takes out. Quick
Look renders a square and pads the rest, so the band has to be centred.
