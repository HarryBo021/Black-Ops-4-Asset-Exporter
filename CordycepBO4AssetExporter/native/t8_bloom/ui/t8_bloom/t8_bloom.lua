-- t8_bloom: loads t8_bloom.dll (BO4's bloom limit in BO3's bloom, for effects exported with BO4's real brightness values).
-- Load it from the map's client script with luiLoad( "ui.t8_bloom.t8_bloom" ). The DLL sits in the map's zone folder.
-- The DLL logs to t8_bloom.log next to itself.
if T8Bloom == nil then
	EnableGlobals()
	T8Bloom = { loaded = false }
	local path = ".\\usermaps\\" .. Engine.GetCurrentMap() .. "\\zone\\t8_bloom.dll"
	local ok, err = pcall( function ()
		local init, loadError = require( "package" ).loadlib( path, "init" )
		if not init then
			error( "couldn't load " .. path .. ": " .. tostring( loadError ) )
		end
		init()
		T8Bloom.loaded = true
	end )
	if not ok then
		Engine.ComError( Enum.errorCode.ERROR_UI, "t8_bloom: " .. tostring( err ) )
	end
end
