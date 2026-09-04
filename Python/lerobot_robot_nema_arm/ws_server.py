import asyncio
import json
import threading
import time
import logging
import websockets
from typing import Any, Dict

logging.basicConfig(level=logging.INFO)

class UnityWSServer:
    _instance = None
    _lock = threading.Lock()

    def __new__(cls):
        with cls._lock:
            if cls._instance is None:
                cls._instance = super(UnityWSServer, cls).__new__(cls)
                cls._instance._init_server()
            return cls._instance

    def _init_server(self):
        self.host = "0.0.0.0"
        self.port = 9091
        self.connected_clients = set()
        self.latest_messages: Dict[str, Any] = {}
        self.topic_locks: Dict[str, threading.Lock] = {}
        
        self.loop = asyncio.new_event_loop()
        self.server_thread = threading.Thread(target=self._run_loop, daemon=True)
        self.server_thread.start()
        
        # Wait a moment for server to start
        time.sleep(0.5)

    def _run_loop(self):
        try:
            asyncio.set_event_loop(self.loop)
            self.loop.run_until_complete(self._start_server())
            self.loop.run_forever()
        except Exception as e:
            print(f"CRITICAL WSSERVER THREAD ERROR: {e}")

    async def _start_server(self):
        self.server = await websockets.serve(self._handler, self.host, self.port, ping_interval=None, ping_timeout=None)
        print(f"[WSServer] Running on ws://{self.host}:{self.port}")

    async def _handler(self, websocket):
        print(f"[WSServer] Client connected: {websocket.remote_address}")
        self.connected_clients.add(websocket)
        try:
            async for message in websocket:
                try:
                    data = json.loads(message)
                    topic = data.get("topic")
                    if topic:
                        if topic not in self.topic_locks:
                            self.topic_locks[topic] = threading.Lock()
                        with self.topic_locks[topic]:
                            self.latest_messages[topic] = data
                except Exception as e:
                    print(f"[WSServer] Error parsing msg: {e}")
        except websockets.exceptions.ConnectionClosed:
            print("[WSServer] Client disconnected")
        except Exception as e:
            print(f"[WSServer] Client disconnected with error: {e}")
        finally:
            self.connected_clients.remove(websocket)

    def get_latest_message(self, topic: str) -> Dict[str, Any]:
        if topic not in self.topic_locks:
            return None
        with self.topic_locks[topic]:
            return self.latest_messages.get(topic)

    def publish(self, topic: str, msg: Dict[str, Any]):
        payload = {
            "op": "publish",
            "topic": topic,
            "msg": msg
        }
        json_str = json.dumps(payload)
        
        async def _send():
            if not self.connected_clients:
                return
            for client in list(self.connected_clients):
                try:
                    await client.send(json_str)
                except Exception:
                    pass
            
        asyncio.run_coroutine_threadsafe(_send(), self.loop)

    def shutdown(self):
        if self.loop.is_running():
            self.loop.call_soon_threadsafe(self.loop.stop)
            self.server_thread.join()


