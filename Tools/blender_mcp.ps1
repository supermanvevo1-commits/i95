# Opens Blender 5.3 ready for Claude: the MCP for Blender add-on listening (it auto-starts on port 9876) and Poly Haven
# (free CC0 textures, skies and models) switched on. Sketchfab is switched on too when SKETCHFAB_TOKEN is set; the key goes
# straight into Blender and is never printed.
# Usage: Tools\blender_mcp.ps1 [file.blend]
param([string]$File = "")
$blender = "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
$py = @"
import bpy, os
s = bpy.context.scene
s.blendermcp_use_polyhaven = True
key = os.environ.get('SKETCHFAB_TOKEN', '')
if key and hasattr(s, 'blendermcp_sketchfab_api_key'):
    s.blendermcp_use_sketchfab = True
    s.blendermcp_sketchfab_api_key = key
print('Blender ready for MCP')
"@
$args = @()
if ($File) { $args += $File }
$args += @("--python-expr", $py)
Start-Process $blender -ArgumentList $args
"Blender starting; the MCP connection listens on localhost:9876"
