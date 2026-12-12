// Khoanh vòng tròn lên ảnh lỗi (InspectionQC – phần F. Details of Defect Found).
// Ảnh nằm ở trình duyệt (data URL) nên xuất lại được, không dính lỗi CORS của ảnh trên server.
// Vòng tròn lưu theo toạ độ chuẩn hoá (x, y theo tỉ lệ 0–1 của ảnh; r theo tỉ lệ cạnh ngắn) để
// canvas co giãn theo màn hình mà vị trí vẫn đúng; khi xuất vẽ lại ở độ phân giải gốc.
window.defectAnnotate = (function () {
    var COLOR = '#e53935';

    function st(id) {
        var c = document.getElementById(id);
        return c && c.__annot ? c.__annot : null;
    }

    function strokeFor(s, scale) {
        return Math.max(3, Math.min(s.img.naturalWidth, s.img.naturalHeight) * 0.008) * scale;
    }

    function layout(s) {
        // Đo theo khung ngoài: khung bọc canvas là inline-block nên co theo chính canvas
        var c = s.canvas, wrap = c.parentElement, parent = wrap && wrap.parentElement ? wrap.parentElement : wrap;
        var natW = s.img.naturalWidth, natH = s.img.naturalHeight;
        if (!natW || !natH || !parent) return;
        var availW = Math.min(parent.clientWidth || natW, 560);   // desktop: tối đa 560px như ô chụp
        var maxH = Math.max(240, window.innerHeight * 0.6);
        var scale = Math.min(availW / natW, maxH / natH);
        var cssW = Math.round(natW * scale), cssH = Math.round(natH * scale);
        var dpr = window.devicePixelRatio || 1;
        c.style.width = cssW + 'px';
        c.style.height = cssH + 'px';
        c.width = Math.round(cssW * dpr);
        c.height = Math.round(cssH * dpr);
        s.scale = scale;
        s.dpr = dpr;
        draw(s);
    }

    function draw(s) {
        var c = s.canvas, ctx = c.getContext('2d');
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.clearRect(0, 0, c.width, c.height);
        ctx.drawImage(s.img, 0, 0, c.width, c.height);
        var k = s.scale * s.dpr;
        paintCircles(ctx, s, s.img.naturalWidth * k, s.img.naturalHeight * k, strokeFor(s, k), true);
    }

    function paintCircles(ctx, s, w, h, lw, showSel) {
        var m = Math.min(w, h);
        s.circles.forEach(function (o, i) {
            ctx.beginPath();
            ctx.arc(o.x * w, o.y * h, o.r * m, 0, Math.PI * 2);
            ctx.lineWidth = lw;
            ctx.strokeStyle = COLOR;
            ctx.stroke();
            if (showSel && i === s.sel) {           // vòng đang chọn: thêm viền đứt trắng để dễ thấy
                ctx.setLineDash([lw * 2, lw * 2]);
                ctx.lineWidth = Math.max(1, lw / 2);
                ctx.strokeStyle = '#ffffff';
                ctx.stroke();
                ctx.setLineDash([]);
            }
        });
    }

    function toNorm(s, e) {
        var r = s.canvas.getBoundingClientRect();
        return { x: (e.clientX - r.left) / r.width, y: (e.clientY - r.top) / r.height, w: r.width, h: r.height };
    }

    function hit(s, p) {
        var m = Math.min(p.w, p.h);
        for (var i = s.circles.length - 1; i >= 0; i--) {
            var o = s.circles[i];
            var dx = (p.x - o.x) * p.w, dy = (p.y - o.y) * p.h;
            if (Math.sqrt(dx * dx + dy * dy) <= o.r * m + 12) return i;
        }
        return -1;
    }

    function attach(s) {
        var c = s.canvas;
        c.style.touchAction = 'none';               // kéo vòng tròn không làm cuộn trang (iPhone)
        c.addEventListener('pointerdown', function (e) {
            var p = toNorm(s, e), i = hit(s, p);
            if (i < 0) {
                s.circles.push({ x: p.x, y: p.y, r: s.size });
                i = s.circles.length - 1;
            }
            s.sel = i;
            s.drag = { dx: p.x - s.circles[i].x, dy: p.y - s.circles[i].y, id: e.pointerId };
            try { c.setPointerCapture(e.pointerId); } catch (_) { }
            draw(s);
            e.preventDefault();
        });
        c.addEventListener('pointermove', function (e) {
            if (!s.drag || s.drag.id !== e.pointerId) return;
            var p = toNorm(s, e), o = s.circles[s.sel];
            if (!o) return;
            o.x = Math.min(1, Math.max(0, p.x - s.drag.dx));
            o.y = Math.min(1, Math.max(0, p.y - s.drag.dy));
            draw(s);
            e.preventDefault();
        });
        var end = function (e) { if (s.drag && s.drag.id === e.pointerId) s.drag = null; };
        c.addEventListener('pointerup', end);
        c.addEventListener('pointercancel', end);
        s.onResize = function () { layout(s); };
        window.addEventListener('resize', s.onResize);
    }

    return {
        // Đã gắn ảnh vào canvas này chưa (canvas bị Blazor tạo lại khi đổi bước thì phải init lại)
        has: function (id) { return !!st(id); },

        init: function (id, dataUrl, size) {
            var c = document.getElementById(id);
            if (!c) return Promise.resolve(false);
            if (c.__annot && c.__annot.onResize) window.removeEventListener('resize', c.__annot.onResize);
            return new Promise(function (resolve) {
                var img = new Image();
                img.onload = function () {
                    var s = { canvas: c, img: img, circles: [], sel: -1, size: size || 0.12, scale: 1, dpr: 1 };
                    c.__annot = s;
                    attach(s);
                    layout(s);
                    resolve(true);
                };
                img.onerror = function () { resolve(false); };
                img.src = dataUrl;
            });
        },

        // Kích thước cho vòng đang chọn và các vòng đặt sau (tỉ lệ theo cạnh ngắn của ảnh)
        setSize: function (id, size) {
            var s = st(id); if (!s) return;
            s.size = size;
            if (s.sel >= 0 && s.circles[s.sel]) s.circles[s.sel].r = size;
            draw(s);
        },

        undo: function (id) {
            var s = st(id); if (!s || !s.circles.length) return;
            s.circles.splice(s.sel >= 0 ? s.sel : s.circles.length - 1, 1);
            s.sel = s.circles.length - 1;
            draw(s);
        },

        clear: function (id) {
            var s = st(id); if (!s) return;
            s.circles = []; s.sel = -1;
            draw(s);
        },

        count: function (id) { var s = st(id); return s ? s.circles.length : 0; },

        // Ảnh gốc + vòng tròn ở độ phân giải thật → data URL JPEG
        exportJpeg: function (id, quality) {
            var s = st(id); if (!s) return '';
            var w = s.img.naturalWidth, h = s.img.naturalHeight;
            var t = document.createElement('canvas');
            t.width = w; t.height = h;
            var ctx = t.getContext('2d');
            ctx.fillStyle = '#ffffff';
            ctx.fillRect(0, 0, w, h);
            ctx.drawImage(s.img, 0, 0, w, h);
            paintCircles(ctx, s, w, h, strokeFor(s, 1), false);
            return t.toDataURL('image/jpeg', quality || 0.9);
        },

        reset: function (id) {
            var c = document.getElementById(id);
            if (c && c.__annot) {
                if (c.__annot.onResize) window.removeEventListener('resize', c.__annot.onResize);
                c.__annot = null;
            }
        }
    };
})();
