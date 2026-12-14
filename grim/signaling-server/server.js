/**
 * GrimCodex Voice Chat - WebSocket Signaling & Audio Relay Server (v2.1)
 * Designed for Cloudflare Proxy (WSS / HTTPS Port 443)
 *
 * Optimizations (v2.1):
 * - O(1) room indexing (Map<"server|map|cell", Set<ws>>) instead of scanning all clients per audio packet
 * - Instant `room_peers` snapshot on join + `peer_status` JSON broadcast for mute/deafen icons
 * - Server-side Deafen drop (0 KB/s audio sent to deafened clients)
 * - Fixed heartbeat loop early-return bug on stale clients
 * - 100% backward compatible with older clients
 *
 * Setup di Ubuntu VPS:
 * 1. npm install ws
 * 2. pm2 restart voice-relay   (atau: pm2 start server.js --name "voice-relay")
 */

const http = require('http');
const { WebSocketServer, WebSocket } = require('ws');

const PORT = process.env.PORT || 7030;

// O(1) room index: "server|map|cell" -> Set<WebSocket>
const rooms = new Map();

function makeRoomKey(serverName, map, cell) {
    if (!serverName || !map || !cell) return '';
    return `${serverName}|${map}|${cell}`;
}

function addToRoom(ws, key) {
    if (!key) return;
    let set = rooms.get(key);
    if (!set) {
        set = new Set();
        rooms.set(key, set);
    }
    set.add(ws);
    ws.roomKey = key;
}

function removeFromRoom(ws) {
    const key = ws.roomKey;
    if (!key) return;
    const set = rooms.get(key);
    if (set) {
        set.delete(ws);
        if (set.size === 0) {
            rooms.delete(key);
        }
    }
    ws.roomKey = '';
}

function broadcastToRoom(roomKey, payload, excludeWs) {
    if (!roomKey) return;
    const set = rooms.get(roomKey);
    if (!set) return;
    for (const client of set) {
        if (client !== excludeWs && client.readyState === WebSocket.OPEN) {
            client.send(payload);
        }
    }
}

function sendRoomPeersSnapshot(ws) {
    if (!ws.roomKey || ws.readyState !== WebSocket.OPEN) return;
    const set = rooms.get(ws.roomKey);
    const peers = [];
    if (set) {
        for (const client of set) {
            if (client !== ws && client.readyState === WebSocket.OPEN && client.username) {
                peers.push({
                    u: client.username,
                    m: client.muted ? 1 : 0,
                    d: client.deafened ? 1 : 0
                });
            }
        }
    }
    ws.send(JSON.stringify({
        action: 'room_peers',
        peers
    }));
}

function broadcastPeerStatus(ws) {
    if (!ws.roomKey || !ws.username) return;
    const payload = JSON.stringify({
        action: 'peer_status',
        username: ws.username,
        muted: !!ws.muted,
        deafened: !!ws.deafened
    });
    broadcastToRoom(ws.roomKey, payload, ws);
}

function broadcastOffline(username, roomKey, senderWs) {
    if (!username || !roomKey) return;
    const payload = JSON.stringify({
        action: 'offline',
        username
    });
    broadcastToRoom(roomKey, payload, senderWs);
}

// HTTP Server untuk health-check dan WebSocket upgrade
const server = http.createServer((req, res) => {
    res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8' });
    res.end(`GrimCodex Voice Relay Server v2.1 RUNNING (clients=${wss.clients.size}, rooms=${rooms.size})\n`);
});

// WebSocket Server
const wss = new WebSocketServer({ server });

console.log('===========================================================');
console.log(` GrimCodex WebSocket Voice Server v2.1 starting on port ${PORT}...`);
console.log('===========================================================');

wss.on('connection', (ws, req) => {
    const ip = req.headers['cf-connecting-ip'] || req.headers['x-forwarded-for'] || req.socket.remoteAddress;
    console.log(`[WS Connected] Peer connected from ${ip}`);

    ws.isAlive = true;
    ws.username = '';
    ws.server = '';
    ws.map = '';
    ws.cell = '';
    ws.roomKey = '';
    ws.muted = false;
    ws.deafened = false;

    ws.on('pong', () => {
        ws.isAlive = true;
    });

    ws.on('message', (data, isBinary) => {
        try {
            if (isBinary) {
                // --- RELAY AUDIO BINARY (O(1) room lookup + server-side mute/deafen drop) ---
                // Format Paket: [1 byte: username length][username UTF-8][Opus audio payload]
                if (data.length < 2 || !ws.roomKey || ws.muted || ws.deafened) return;

                const room = rooms.get(ws.roomKey);
                if (!room || room.size <= 1) return;

                for (const client of room) {
                    if (
                        client !== ws &&
                        !client.deafened &&
                        client.readyState === WebSocket.OPEN
                    ) {
                        client.send(data, { binary: true });
                    }
                }
                return;
            }

            // --- PRESENCE & STATUS UPDATE (JSON TEXT) ---
            const str = data.toString('utf8');
            const msg = JSON.parse(str);

            if (msg.action === 'update') {
                const oldRoomKey = ws.roomKey;
                const oldUsername = ws.username;

                ws.username = (msg.username || '').trim();
                ws.server = (msg.server || '').trim().toLowerCase();
                ws.map = (msg.map || '').trim().toLowerCase();
                ws.cell = (msg.cell || '').trim().toLowerCase();
                if (typeof msg.muted === 'boolean') ws.muted = msg.muted;
                if (typeof msg.deafened === 'boolean') ws.deafened = msg.deafened;

                const newRoomKey = makeRoomKey(ws.server, ws.map, ws.cell);

                if (oldRoomKey !== newRoomKey) {
                    if (oldRoomKey) {
                        removeFromRoom(ws);
                        if (oldUsername) {
                            broadcastOffline(oldUsername, oldRoomKey, ws);
                        }
                    }
                    if (newRoomKey) {
                        addToRoom(ws, newRoomKey);
                        console.log(`[Presence] ${ws.username} -> ${newRoomKey} (room size=${rooms.get(newRoomKey).size})`);
                        sendRoomPeersSnapshot(ws);
                        broadcastPeerStatus(ws);
                    }
                } else if (newRoomKey) {
                    // Same room periodic keepalive/status sync
                    broadcastPeerStatus(ws);
                }
            } else if (msg.action === 'status') {
                if (typeof msg.muted === 'boolean') ws.muted = msg.muted;
                if (typeof msg.deafened === 'boolean') ws.deafened = msg.deafened;
                if (msg.username && !ws.username) ws.username = String(msg.username).trim();
                console.log(`[Status] ${ws.username} muted=${ws.muted} deafened=${ws.deafened} (${ws.roomKey})`);
                broadcastPeerStatus(ws);
            }
        } catch (err) {
            console.error('[WS Message Error]:', err.message);
        }
    });

    ws.on('close', () => {
        const oldRoomKey = ws.roomKey;
        const uname = ws.username;
        removeFromRoom(ws);
        console.log(`[WS Disconnect] ${uname || 'Anonymous'} disconnected`);
        if (uname && oldRoomKey) {
            broadcastOffline(uname, oldRoomKey, ws);
        }
    });

    ws.on('error', (err) => {
        console.error(`[WS Error] ${ws.username || 'Unknown'}:`, err.message);
    });
});

// Heartbeat berkala (setiap 25 detik) agar koneksi WebSocket melalui Cloudflare Proxy tidak pernah timeout
const interval = setInterval(() => {
    for (const ws of wss.clients) {
        if (!ws.isAlive) {
            console.log(`[Heartbeat Timeout] Terminating inactive client: ${ws.username || 'Unknown'}`);
            ws.terminate();
            continue;
        }
        ws.isAlive = false;
        ws.ping();
    }
}, 25000);

wss.on('close', () => {
    clearInterval(interval);
});

server.listen(PORT, '0.0.0.0', () => {
    console.log(`[OK] Server v2.1 listening on http://0.0.0.0:${PORT}`);
    console.log(`[OK] Ready to receive WSS connections behind Cloudflare / Reverse Proxy!`);
});
