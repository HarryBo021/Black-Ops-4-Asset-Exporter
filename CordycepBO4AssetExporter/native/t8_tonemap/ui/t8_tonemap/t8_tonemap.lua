-- t8_tonemap: loads t8_tonemap.dll (BO4's tonemap - brightness-only BT.2390 curve, bloom before the tonemap - in place of BO3's).
-- Load it from the map's client script with luiLoad( "ui.t8_tonemap.t8_tonemap" ). The DLL sits in the map's zone folder.
-- The DLL logs to t8_tonemap.log next to itself (the shaders it found and swapped).
if T8Tonemap == nil then
	EnableGlobals()
	T8Tonemap = { loaded = false }
	local path = ".\\usermaps\\" .. Engine.GetCurrentMap() .. "\\zone\\t8_tonemap.dll"
	local ok, err = pcall( function ()
		local init, loadError = require( "package" ).loadlib( path, "init" )
		if not init then
			error( "couldn't load " .. path .. ": " .. tostring( loadError ) )
		end
		init()
		T8Tonemap.loaded = true
	end )
	if not ok then
		Engine.ComError( Enum.errorCode.ERROR_UI, "t8_tonemap: " .. tostring( err ) )
	end
end
