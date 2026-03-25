Add-Type -AssemblyName System.Drawing

$dir = "C:\Users\Nightfall\Documents\Project XNA\Project XNA\Project XNAContent\Tiles"
if (!(Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force }

function New-Sprite($path, $drawFunc) {
    $bmp = New-Object System.Drawing.Bitmap(16, 16)
    & $drawFunc $bmp
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "Created: $path"
}

# DIRT
New-Sprite "$dir\dirt.png" {
    param($b)
    $rng = New-Object System.Random(42)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $r = 139 + $rng.Next(-15, 15)
            $g = 69 + $rng.Next(-10, 10)
            $bl = 19 + $rng.Next(-8, 8)
            if ($x -eq 0 -or $x -eq 15 -or $y -eq 0 -or $y -eq 15) {
                $r -= 40; $g -= 20; $bl -= 10
            }
            $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, [Math]::Max(0,[Math]::Min(255,$r)), [Math]::Max(0,[Math]::Min(255,$g)), [Math]::Max(0,[Math]::Min(255,$bl))))
        }
    }
}

# STONE
New-Sprite "$dir\stone.png" {
    param($b)
    $rng = New-Object System.Random(99)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $v = 128 + $rng.Next(-20, 20)
            if ($x -eq 0 -or $x -eq 15 -or $y -eq 0 -or $y -eq 15) { $v -= 30 }
            if (($x -eq 5 -and $y -gt 3 -and $y -lt 10) -or ($x -eq 10 -and $y -gt 7 -and $y -lt 14) -or ($y -eq 8 -and $x -gt 4 -and $x -lt 11)) { $v -= 40 }
            $v = [Math]::Max(0, [Math]::Min(255, $v))
            $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, $v, $v, $v))
        }
    }
}

# GRASS TOP
New-Sprite "$dir\grass_top.png" {
    param($b)
    $rng = New-Object System.Random(42)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $r = 139 + $rng.Next(-15, 15); $g = 69 + $rng.Next(-10, 10); $bl = 19 + $rng.Next(-8, 8)
            if ($x -eq 0 -or $x -eq 15 -or $y -eq 15) { $r -= 40; $g -= 20; $bl -= 10 }
            $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, [Math]::Max(0,[Math]::Min(255,$r)), [Math]::Max(0,[Math]::Min(255,$g)), [Math]::Max(0,[Math]::Min(255,$bl))))
        }
    }
    $rng2 = New-Object System.Random(77)
    for ($x = 0; $x -lt 16; $x++) {
        $h = $rng2.Next(2, 5)
        for ($y = 0; $y -lt $h; $y++) {
            $gv = 120 + $rng2.Next(-30, 30)
            $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, (20 + $rng2.Next(0,20)), [Math]::Max(60,[Math]::Min(200,$gv)), (15 + $rng2.Next(0,15))))
        }
    }
}

# COPPER ORE
New-Sprite "$dir\copper_ore.png" {
    param($b)
    $rng = New-Object System.Random(123)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $v = 128 + $rng.Next(-20, 20)
            if ($x -eq 0 -or $x -eq 15 -or $y -eq 0 -or $y -eq 15) { $v -= 30 }
            $v = [Math]::Max(0, [Math]::Min(255, $v))
            if ($rng.NextDouble() -lt 0.15) {
                $or = 220 + $rng.Next(-20, 20)
                $og = 130 + $rng.Next(-20, 20)
                $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, [Math]::Min(255,$or), [Math]::Min(255,$og), 30))
            } else {
                $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, $v, $v, $v))
            }
        }
    }
}

# IRON ORE
New-Sprite "$dir\iron_ore.png" {
    param($b)
    $rng = New-Object System.Random(456)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $v = 128 + $rng.Next(-20, 20)
            if ($x -eq 0 -or $x -eq 15 -or $y -eq 0 -or $y -eq 15) { $v -= 30 }
            $v = [Math]::Max(0, [Math]::Min(255, $v))
            if ($rng.NextDouble() -lt 0.12) {
                $sv = 200 + $rng.Next(-20, 40)
                $sv = [Math]::Max(180, [Math]::Min(255, $sv))
                $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, $sv, $sv, [Math]::Min(255, $sv + 10)))
            } else {
                $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, $v, $v, $v))
            }
        }
    }
}

# WOOD
New-Sprite "$dir\wood.png" {
    param($b)
    $rng = New-Object System.Random(789)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $base = 100 + [Math]::Sin($x * 0.8) * 15
            $r = [int]($base + $rng.Next(-8, 8))
            $g = [int]($base * 0.6 + $rng.Next(-5, 5))
            $bl = [int]($base * 0.3 + $rng.Next(-3, 3))
            if ($x -eq 0 -or $x -eq 15 -or $y -eq 0 -or $y -eq 15) { $r -= 20; $g -= 12; $bl -= 6 }
            $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, [Math]::Max(0,[Math]::Min(255,$r)), [Math]::Max(0,[Math]::Min(255,$g)), [Math]::Max(0,[Math]::Min(255,$bl))))
        }
    }
}

# LEAVES
New-Sprite "$dir\leaves.png" {
    param($b)
    $rng = New-Object System.Random(321)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $gv = 130 + $rng.Next(-40, 30)
            $r = 20 + $rng.Next(0, 30)
            $bl = 15 + $rng.Next(0, 20)
            if ($rng.NextDouble() -lt 0.1) { $gv -= 30 }
            $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, [Math]::Max(0,$r), [Math]::Max(40,[Math]::Min(200,$gv)), [Math]::Max(0,$bl)))
        }
    }
}

# TORCH
New-Sprite "$dir\torch.png" {
    param($b)
    for ($y = 0; $y -lt 16; $y++) { for ($x = 0; $x -lt 16; $x++) { $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(0, 0, 0, 0)) } }
    for ($y = 6; $y -lt 15; $y++) {
        $b.SetPixel(7, $y, [System.Drawing.Color]::FromArgb(255, 100, 60, 20))
        $b.SetPixel(8, $y, [System.Drawing.Color]::FromArgb(255, 100, 60, 20))
    }
    for ($y = 2; $y -lt 7; $y++) { for ($x = 6; $x -lt 10; $x++) { $b.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, 255, 200, 50)) } }
    $b.SetPixel(7, 1, [System.Drawing.Color]::FromArgb(255, 255, 150, 30))
    $b.SetPixel(8, 1, [System.Drawing.Color]::FromArgb(255, 255, 150, 30))
    $b.SetPixel(5, 4, [System.Drawing.Color]::FromArgb(255, 255, 100, 20))
    $b.SetPixel(10, 4, [System.Drawing.Color]::FromArgb(255, 255, 100, 20))
}

Write-Host "All sprites generated!"
