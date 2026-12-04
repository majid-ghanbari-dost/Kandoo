// Minimal stand-in for the canvas runtime that the PO's .dc.html boards expect
// (support.js is not in this repository; the PO exported only the board markup).
//
// Boards are plain HTML/CSS under <x-dc>. For a static render, the runtime's only
// jobs are:
//   1. define DCLogic (referenced by the trailing <script type="text/x-dc">, which IS
//      never executed — script type "text/x-dc" is inert), and
//   2. move <helmet> children into <head> and unwrap <x-dc> so the markup participates
//      in layout.
// <helmet> is NOT a valid custom-element name (no hyphen), so it cannot be registered
// with customElements; unwrap on DOMContentLoaded instead. Do not ship this as the real
// runtime; it exists so CI can render the boards to PNG.
'use strict';

class DCLogic {}
window.DCLogic = DCLogic;

function unwrapBoardNodes() {
  // helmet first: it lives INSIDE x-dc in the boards; hoisting its children (board CSS)
  // into <head> must happen before x-dc is unwrapped.
  for (const helmet of Array.from(document.querySelectorAll('helmet'))) {
    while (helmet.firstChild) {
      document.head.appendChild(helmet.firstChild);
    }
    helmet.remove();
  }

  for (const root of Array.from(document.querySelectorAll('x-dc'))) {
    const parent = root.parentElement;
    if (!parent) {
      root.remove();
      continue;
    }
    while (root.firstChild) {
      parent.insertBefore(root.firstChild, root);
    }
    root.remove();
  }
}

if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', unwrapBoardNodes);
} else {
  unwrapBoardNodes();
}
