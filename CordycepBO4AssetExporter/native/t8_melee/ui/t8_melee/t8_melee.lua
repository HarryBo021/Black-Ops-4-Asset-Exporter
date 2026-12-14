-- t8_melee: loads t8_melee.dll (BO4 weapon behaviours BO3 can't do from a weapon file, for the weapons t8_weapons.txt next to it names).
-- Load it from the map's client script with luiLoad( "ui.t8_melee.t8_melee" ). The DLL sits in the map's zone folder.
-- The DLL logs to t8_melee.log next to itself (what it hooked, and each weapon it gives BO4's controls).
if T8Melee == nil then
	EnableGlobals()
	T8Melee = { loaded = false }
	local path = ".\\usermaps\\" .. Engine.GetCurrentMap() .. "\\zone\\t8_melee.dll"
	local ok, err = pcall( function ()
		local init, loadError = require( "package" ).loadlib( path, "init" )
		if not init then
			error( "couldn't load " .. path .. ": " .. tostring( loadError ) )
		end
		init()
		T8Melee.loaded = true
	end )
	if not ok then
		Engine.ComError( Enum.errorCode.ERROR_UI, "t8_melee: " .. tostring( err ) )
	end
end
