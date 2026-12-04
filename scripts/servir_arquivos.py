"""Serve uma pasta com CORS em http://127.0.0.1:5200 para testar o app no navegador.
Uso: python scripts/servir_arquivos.py <pasta com os CSV/JSON>
Do navegador: fetch('http://127.0.0.1:5200/arquivo.csv') -> File -> DataTransfer -> input[type=file] (evento change).
"""
import http.server, os, sys
os.chdir(sys.argv[1])
class H(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        self.send_header("Access-Control-Allow-Origin", "*")
        super().end_headers()
http.server.HTTPServer(("127.0.0.1", 5200), H).serve_forever()
