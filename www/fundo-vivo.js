// Living background (quality "Máxima"): the album cover, blurred, turning and folding into itself slowly.
window.FundoVivo = (() => {
  "use strict";
  if (App.quality !== "maxima" || App.solo) return null;
  const cv = document.getElementById("bg-vivo"), gl = cv.getContext("webgl", { alpha: false, antialias: false, depth: false });
  if (!gl) { document.body.classList.remove("q-maxima"); return null; } // no graphics card: keep the still background
  const VS = "attribute vec2 p;varying vec2 u;void main(){u=p*.5+.5;gl_Position=vec4(p,0.,1.);}";
  const FS = `precision highp float;varying vec2 u;uniform sampler2D a,b;uniform float t,k,r;
  mat2 rot(float x){float c=cos(x),s=sin(x);return mat2(c,-s,s,c);}
  vec3 tex(vec2 q){return mix(texture2D(a,q).rgb,texture2D(b,q).rgb,k);}
  void main(){
    vec2 p=(u-.5)*vec2(r,1.);float d=length(p);
    p=rot(1.3*sin(t*.11)*(1.1-d))*p;                                   // slow swirl
    p+=.09*sin(p.yx*3.7+vec2(t*.31,t*-.27));                           // folds
    vec2 c1=vec2(.55*r*cos(t*.13),.38*sin(t*.17)),c2=vec2(.5*r*cos(t*-.10+2.),.42*sin(t*.12+4.));
    vec3 c=tex(rot(t*.09)*p*.62+.5);                                   // three copies, each turning its own way
    c=mix(c,tex(rot(-t*.14)*(p-c1)*.8+.5),smoothstep(.95,.05,length(p-c1)));
    c=mix(c,tex(rot(t*.19+1.)*(p-c2)*1.05+.5),smoothstep(.8,.05,length(p-c2))*.85);
    float n=fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453);
    gl_FragColor=vec4(c+(n-.5)/255.,1.);                               // a grain of noise hides colour steps
  }`;
  const N = 64, small = document.createElement("canvas"); small.width = small.height = N;
  const x = small.getContext("2d"), tex = []; let uT, uK, uR;
  let front = 0, k = 0, token = 0, t = Math.random() * 200, last = performance.now(), shown = null;
  function upload(i, src) {
    gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, tex[i]);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGB, gl.RGB, gl.UNSIGNED_BYTE, src);
  }
  function setup() {
    const pr = gl.createProgram();
    for (const [type, code] of [[gl.VERTEX_SHADER, VS], [gl.FRAGMENT_SHADER, FS]]) { const s = gl.createShader(type); gl.shaderSource(s, code); gl.compileShader(s); gl.attachShader(pr, s); }
    gl.bindAttribLocation(pr, 0, "p"); gl.linkProgram(pr); gl.useProgram(pr);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    for (let i = 0; i < 2; i++) {
      tex[i] = gl.createTexture(); upload(i, small);
      for (const w of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T]) gl.texParameteri(gl.TEXTURE_2D, w, gl.MIRRORED_REPEAT);
      for (const f of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER]) gl.texParameteri(gl.TEXTURE_2D, f, gl.LINEAR);
    }
    gl.uniform1i(gl.getUniformLocation(pr, "a"), 0); gl.uniform1i(gl.getUniformLocation(pr, "b"), 1);
    uT = gl.getUniformLocation(pr, "t"); uK = gl.getUniformLocation(pr, "k"); uR = gl.getUniformLocation(pr, "r");
  }
  x.fillStyle = "#0b0b12"; x.fillRect(0, 0, N, N); setup();
  cv.addEventListener("webglcontextlost", (e) => e.preventDefault());
  cv.addEventListener("webglcontextrestored", setup);
  function setCover(url) {
    if (!url || url === shown) return; shown = url; const mine = ++token, img = new Image();
    if (/^https?:/i.test(url)) img.crossOrigin = "anonymous";
    img.onload = () => {
      if (mine !== token) return;
      x.filter = "blur(5px) saturate(1.5)"; x.drawImage(img, -8, -8, N + 16, N + 16); x.filter = "none";
      front ^= 1; try { upload(front, small); } catch (_) {}
    };
    img.src = url;
  }
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.1, (now - last) / 1000); last = now; t += dt;
    k += Math.sign(front - k) * Math.min(Math.abs(front - k), dt / 1.2); // old cover melts into the new one
    // soft picture: a small canvas stretched by the browser looks the same and costs far less
    const w = 480, h = Math.max(120, Math.round(w * innerHeight / Math.max(1, innerWidth)));
    if (cv.width !== w || cv.height !== h) { cv.width = w; cv.height = h; gl.viewport(0, 0, w, h); }
    gl.uniform1f(uT, t); gl.uniform1f(uK, k * k * (3 - 2 * k)); gl.uniform1f(uR, w / h); gl.drawArrays(gl.TRIANGLES, 0, 3);
  }
  requestAnimationFrame(frame);
  return { setCover };
})();
