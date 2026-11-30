// Minimal stand-in for the canvas runtime that the PO's .dc.html boards expect
// (support.js is not in this repository; the PO exported only the board markup).
//
// Boards are plain HTML/CSS under <x-dc>; the runtime's job for a static render is:
//   1. define DCLogic (referenced by the trailing <script type="text/x-dc"> — inert,
//      never executed), and
//   2. unwrap <x-dc> and <helmet> so the markup participates in layout.
// This stub does exactly those two things and nothing else. Do not ship it as the
// real runtime; it exists so CI can render the boards to PNG.
'use strict';

class DCLogic {}
window.DCLogic = DCLogic;

customElements.define('helmet', class extends HTMLElement {
  connectedCallback() {
    const head = document.head;
    while (this.firstChild) {
      head.appendChild(this.firstChild);
    }
    this.remove();
  }
});

customElements.define('x-dc', class extends HTMLElement {
  connectedCallback() {
    const parent = this.parentElement;
    if (!parent) {
      this.remove();
      return;
    }
    while (this.firstChild) {
      parent.insertBefore(this.firstChild, this);
    }
    this.remove();
  }
});
