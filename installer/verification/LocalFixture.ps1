# Only for the disconnected synthetic Windows lab. Accept one local rewrite.
if ($env:COMPUTERNAME -notin 'NERVOS-KEEP','NERVOS-REMOVE') { throw 'Lab only' }
$ErrorActionPreference = 'Stop'
$server = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,11434)
$server.Start()
try {
    'ready'
    $complete = $false
    while (!$complete) {
        $client = $server.AcceptTcpClient()
        try {
            $stream = $client.GetStream()
            $stream.ReadTimeout = 10000
            $reader = [IO.StreamReader]::new($stream,[Text.Encoding]::ASCII)
            $route = $reader.ReadLine().Split(' ')[1]
            $length = 0
            while ($header = $reader.ReadLine()) {
                if ($header -match '^Content-Length: (\d+)$') { $length = [int]$Matches[1] }
            }
            if ($length -gt 4096) { throw 'Unexpected fixture size' }
            if ($length) { $null = $reader.ReadBlock([char[]]::new($length),0,$length) }
            'request'
            $body = switch ($route) {
                '/api/status' { '{"cloud":{"disabled":true}}' }
                '/api/tags' {
                    '{"models":[{"name":"lab:1b","model":"lab:1b","digest":"' + ('a' * 64) +
                        '","details":{"format":"gguf"},"capabilities":["completion"]}]}'
                }
                '/api/show' {
                    '{"model_info":{"general.architecture":"test","test.context_length":8192},"details":{"format":"gguf"},"capabilities":["completion"]}'
                }
                '/api/chat' {
                    Start-Sleep 6
                    $complete = $true
                    '{"done":true,"done_reason":"stop","message":{"role":"assistant","content":"Synthetic retained result"}}'
                }
                default { throw 'Unexpected route' }
            }
            $lines = 'HTTP/1.1 200 OK','Content-Type: application/json','Connection: close',"Content-Length: $($body.Length)",'',$body
            $bytes = [Text.Encoding]::ASCII.GetBytes(($lines -join [Environment]::NewLine))
            $stream.Write($bytes,0,$bytes.Length)
        } finally { $client.Dispose() }
    }
} finally { $server.Stop() }
