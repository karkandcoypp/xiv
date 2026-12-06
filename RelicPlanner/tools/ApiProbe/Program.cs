using Dalamud.Bindings.ImGui;
foreach(var t in new[]{typeof(ImGuiPayloadPtr),typeof(ImGui)}) foreach(var m in t.GetMembers()) if(t == typeof(ImGuiPayloadPtr) || m.Name.Contains("DragDropPayload")) Console.WriteLine(m);
