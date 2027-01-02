import CoreAudio

// Read device status only. No audio stream or input device is opened.
func isSystemAudioPlaying() -> Bool {
    func property(_ object:AudioObjectID, _ selector:AudioObjectPropertySelector) -> UInt32? {
        var address = AudioObjectPropertyAddress(mSelector:selector,
            mScope:kAudioObjectPropertyScopeGlobal, mElement:kAudioObjectPropertyElementMain)
        var value:UInt32 = 0
        var size = UInt32(MemoryLayout<UInt32>.size)
        guard AudioObjectGetPropertyData(object,&address,0,nil,&size,&value) == 0,
              size == UInt32(MemoryLayout<UInt32>.size) else { return nil }
        return value
    }
    guard let device = property(AudioObjectID(kAudioObjectSystemObject),kAudioHardwarePropertyDefaultOutputDevice),
          device != kAudioObjectUnknown else { return false }
    return (property(device,kAudioDevicePropertyDeviceIsRunningSomewhere) ?? 0) != 0
}
