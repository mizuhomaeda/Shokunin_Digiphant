# The pictograms on the start screen

Flat pictures, drawn as SVG here and exported to PNG in
`Assets/StudentWork/UI/Icons/`, which is what the stylesheet points at.

Three pictures, one per step of a plate. They are solid shapes in the game's
own colours, because food is a thing and a thing can be drawn.

There were three more, one per player, drawing each gesture. Every version
of them looked wrong, drawn by hand and built from an icon set alike, so the
three player panels carry the move in words instead. The words are in the
layout file, not here.

To change one, edit its SVG and run:

    qlmanage -t -s 560 -o . NAME.svg
    sips -c 320 560 NAME.svg.png --out NAME.png

Every SVG is a 280 by 280 square with the art inside a 280 by 160 band in the
middle of it, which is what the crop in the second command takes out. Quick
Look renders a square and pads the rest, so the band has to be centred.
