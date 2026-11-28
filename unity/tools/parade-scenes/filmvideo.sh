# Read by unity/tools/parade.sh for the scene filmvideo (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). filmvideo (24 Nov, design: a film to watch on his phone): PARADE_FILMVIDEO is "<film id>:<out.mp4>" (both may be left out); the window is 1280 x 720, the video's own size.
extra+=(-filmvideo "${PARADE_FILMVIDEO:-}")
