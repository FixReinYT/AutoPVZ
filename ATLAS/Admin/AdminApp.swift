import SwiftUI
@main struct AtlasAdminApp: App { var body: some Scene { WindowGroup { Admin() } } }
struct Admin: View {
 @AppStorage("endpoint") var endpoint="http://localhost:8080"
 @State var token=""; @State var name=""; @State var price=""; @State var stock=""; @State var image=""
 @State var products=[Product](); @State var orders=[Order](); @State var message=""
 var api: API { API(base:endpoint,token:token) }
 var body: some View {
 NavigationStack { Form {
 Section("Подключение"){ TextField("API",text:$endpoint).textInputAutocapitalization(.never); SecureField("Токен администратора",text:$token); Button("Обновить"){Task{await refresh()}} }
 Section("Новый товар"){ TextField("Название",text:$name); TextField("Цена, ₽",text:$price).keyboardType(.numberPad); TextField("Остаток",text:$stock).keyboardType(.numberPad); TextField("HTTPS URL фотографии",text:$image).textInputAutocapitalization(.never); Button("Опубликовать"){Task{await publish()}} }
 Section("Каталог"){ ForEach(products){p in Text("\(p.name) · \(p.price) ₽ · остаток \(p.stock)") } }
 Section("Заказы"){ ForEach(orders){o in VStack(alignment:.leading){Text(o.id); Text("\(o.total) ₽ · "+o.status); Button("Готов к выдаче"){Task{await ready(o)}}.disabled(o.status != "created")}} }
 Text(message)
 }.navigationTitle("ATLAS Admin") }
 }
 func refresh() async { do { products=try await api.call("/products"); orders=try await api.call("/admin/orders"); message="" } catch {message=error.localizedDescription} }
 func publish() async { guard let p=Int(price),p>0,let s=Int(stock),s>=0,!name.isEmpty else {message="Проверьте поля";return}
 do { let product=Product(id:UUID().uuidString,name:name,price:p,stock:s,image:image); let _:Product=try await api.call("/admin/products",method:"POST",body:JSONEncoder().encode(product)); name="";price="";stock="";image="";await refresh() } catch {message=error.localizedDescription}
 }
 func ready(_ o:Order) async { do {let _:Order=try await api.call("/admin/orders/"+o.id+"/ready",method:"POST");await refresh()} catch {message=error.localizedDescription} }
}
