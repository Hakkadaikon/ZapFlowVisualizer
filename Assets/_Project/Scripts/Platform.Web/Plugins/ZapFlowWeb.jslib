// ブラウザーの WebSocket とクリップボード。C# 側は WebTransport.cs と WebClipboard.cs
mergeInto(LibraryManager.library, {
  $ZapFlow: { next: 1, sockets: {} },

  // 知らせの種類: 0 = つながった、1 = 文字列が届いた、2 = 切れた
  ZapFlowSocketOpen__deps: ['$ZapFlow', '$stringToNewUTF8', 'free'],
  ZapFlowSocketOpen: function (urlPointer, maxLength, callback) {
    var id = ZapFlow.next++;
    var notify = function (kind, text) {
      var pointer = text ? stringToNewUTF8(text) : 0;
      {{{ makeDynCall('viii', 'callback') }}}(id, kind, pointer);
      if (pointer) _free(pointer);
    };
    try {
      var socket = new WebSocket(UTF8ToString(urlPointer));
      ZapFlow.sockets[id] = socket;
      socket.onopen = function () { notify(0); };
      socket.onmessage = function (e) {
        if (typeof e.data === 'string' && e.data.length <= maxLength) notify(1, e.data);
      };
      socket.onclose = function () { if (ZapFlow.sockets[id]) { delete ZapFlow.sockets[id]; notify(2); } };
    } catch (e) { return 0; }
    return id;
  },

  ZapFlowSocketSend__deps: ['$ZapFlow'],
  ZapFlowSocketSend: function (id, textPointer) {
    var socket = ZapFlow.sockets[id];
    if (socket && socket.readyState === 1) socket.send(UTF8ToString(textPointer));
  },

  ZapFlowSocketClose__deps: ['$ZapFlow'],
  ZapFlowSocketClose: function (id) {
    var socket = ZapFlow.sockets[id];
    if (!socket) return;
    delete ZapFlow.sockets[id];
    socket.onopen = socket.onmessage = socket.onclose = null;
    socket.close();
  },

  // 結果は、あとから callback に 1（書き込めた）か 0 で知らせる
  ZapFlowCopy: function (textPointer, callback) {
    var notify = function (ok) { {{{ makeDynCall('vi', 'callback') }}}(ok); };
    if (!navigator.clipboard) { notify(0); return; }
    navigator.clipboard.writeText(UTF8ToString(textPointer)).then(function () { notify(1); }, function () { notify(0); });
  },
});
